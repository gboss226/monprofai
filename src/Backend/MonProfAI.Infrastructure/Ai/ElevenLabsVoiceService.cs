using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Infrastructure.Ai;

/// <summary>The tutor's voice from ElevenLabs (text to speech only; transcription comes from another service).</summary>
public sealed class ElevenLabsVoiceService : IVoiceService
{
    private readonly HttpClient? _http;
    private readonly AiOptions.ElevenLabsOptions _options;
    private readonly ILogger<ElevenLabsVoiceService> _logger;

    public ElevenLabsVoiceService(
        string? apiKey, AiOptions options, ILogger<ElevenLabsVoiceService> logger, HttpClient? httpClient = null)
    {
        _options = options.ElevenLabs;
        _logger = logger;
        if (string.IsNullOrWhiteSpace(apiKey))
            return;

        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds) };
        _http.BaseAddress ??= new Uri(_options.BaseUrl.EndsWith('/') ? _options.BaseUrl : _options.BaseUrl + "/");
        _http.DefaultRequestHeaders.Add("xi-api-key", apiKey);
    }

    public bool CanSpeak => _http is not null;

    public bool CanTranscribe => false;

    public async Task<Stream> SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        if (_http is null)
        {
            _logger.LogError("Voice call refused: {Variable} is not set", AiOptions.ElevenLabsKeyVariable);
            throw new AiServiceException(AiErrorKind.NotConfigured);
        }

        var body = new JsonObject
        {
            ["text"] = text,
            ["model_id"] = _options.Model,
            ["language_code"] = "fr",
        };
        var path = $"text-to-speech/{Uri.EscapeDataString(_options.VoiceId)}/stream?output_format={Uri.EscapeDataString(_options.OutputFormat)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw Translate(ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            var status = response.StatusCode;
            response.Dispose();
            // ElevenLabs reports an exhausted character quota as a 401 with this status in the body.
            if (detail.Contains("quota_exceeded", StringComparison.OrdinalIgnoreCase))
                status = HttpStatusCode.TooManyRequests;
            throw Translate(new OpenAiApiException(status, detail));
        }

        // Not disposed here: the caller reads the audio as it arrives and disposes the stream.
        return await response.Content.ReadAsStreamAsync(cancellationToken);
    }

    public Task<string> TranscribeAsync(
        Stream audio, string fileName, string contentType, CancellationToken cancellationToken = default) =>
        throw new AiServiceException(AiErrorKind.NotConfigured);

    private AiServiceException Translate(Exception ex)
    {
        var kind = OpenAiHttp.Classify(ex);
        _logger.LogError(ex, "Voice provider call failed ({Kind})", kind);
        return new AiServiceException(kind, ex);
    }
}

/// <summary>The voice from one service and the transcription from another (e.g. ElevenLabs and OpenAI).</summary>
public sealed class CombinedVoiceService(IVoiceService speech, IVoiceService transcription) : IVoiceService
{
    public bool CanSpeak => speech.CanSpeak;

    public bool CanTranscribe => transcription.CanTranscribe;

    public Task<Stream> SpeakAsync(string text, CancellationToken cancellationToken = default) =>
        speech.SpeakAsync(text, cancellationToken);

    public Task<string> TranscribeAsync(
        Stream audio, string fileName, string contentType, CancellationToken cancellationToken = default) =>
        transcription.TranscribeAsync(audio, fileName, contentType, cancellationToken);
}

/// <summary>Keeps what each voice call used (characters spoken, recordings written down) for the statistics.</summary>
public sealed class MeteredVoiceService(IVoiceService inner, IAiUsageRecorder usage, string provider, string model) : IVoiceService
{
    public bool CanSpeak => inner.CanSpeak;

    public bool CanTranscribe => inner.CanTranscribe;

    public async Task<Stream> SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        var audio = await inner.SpeakAsync(text, cancellationToken);
        await usage.RecordAsync(new AiUsageRecord(provider, model, Domain.Entities.AiUsageKind.Speech, Characters: text.Length));
        return audio;
    }

    public async Task<string> TranscribeAsync(
        Stream audio, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        var text = await inner.TranscribeAsync(audio, fileName, contentType, cancellationToken);
        await usage.RecordAsync(new AiUsageRecord(provider, model, Domain.Entities.AiUsageKind.Transcription));
        return text;
    }
}
