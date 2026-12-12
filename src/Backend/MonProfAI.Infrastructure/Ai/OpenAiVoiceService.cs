using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Infrastructure.Ai;

/// <summary><see cref="IVoiceService"/> backed by OpenAI's speech (text to speech) and transcription APIs.</summary>
public sealed class OpenAiVoiceService : IVoiceService
{
    /// <summary>Words the transcription should expect: maths vocabulary that is often misheard.</summary>
    private const string TranscriptionHint =
        "Élève en cours de mathématiques : dérivée, primitive, intégrale, vecteur, nombre complexe, module, argument, " +
        "racine carrée, au carré, puissance, fraction, équation, inéquation, fonction, exponentielle, logarithme, " +
        "suite, limite, probabilité, x, y, n, pi, thêta.";

    private readonly HttpClient? _http;
    private readonly AiOptions _options;
    private readonly ILogger<OpenAiVoiceService> _logger;

    public OpenAiVoiceService(
        string? apiKey, AiOptions options, ILogger<OpenAiVoiceService> logger, HttpClient? httpClient = null)
    {
        _options = options;
        _logger = logger;
        if (!string.IsNullOrWhiteSpace(apiKey))
            _http = OpenAiHttp.Create(apiKey, options, httpClient);
    }

    public bool CanSpeak => _http is not null;

    public bool CanTranscribe => _http is not null;

    public async Task<Stream> SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["model"] = _options.OpenAi.SpeechModel,
            ["voice"] = _options.OpenAi.Voice,
            ["input"] = text,
            ["response_format"] = "mp3",
        };
        if (!string.IsNullOrWhiteSpace(_options.OpenAi.VoiceInstructions))
            body["instructions"] = _options.OpenAi.VoiceInstructions;

        using var request = new HttpRequestMessage(HttpMethod.Post, "audio/speech")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        // The response is not disposed here: the caller reads the audio as it arrives and disposes the stream.
        var response = await SendAsync(request, cancellationToken);
        return await response.Content.ReadAsStreamAsync(cancellationToken);
    }

    public async Task<string> TranscribeAsync(
        Stream audio, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(audio);
        file.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var type)
            ? type
            : new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        form.Add(new StringContent(_options.OpenAi.TranscriptionModel), "model");
        form.Add(new StringContent("fr"), "language");
        form.Add(new StringContent(TranscriptionHint), "prompt");
        form.Add(new StringContent("json"), "response_format");

        using var request = new HttpRequestMessage(HttpMethod.Post, "audio/transcriptions") { Content = form };
        using var response = await SendAsync(request, cancellationToken);
        try
        {
            var json = await JsonNode.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return (json?["text"]?.GetValue<string>() ?? "").Trim();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw Translate(ex);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_http is null)
        {
            _logger.LogError("Voice call refused: {Variable} is not set", AiOptions.OpenAiKeyVariable);
            throw new AiServiceException(AiErrorKind.NotConfigured);
        }

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw Translate(ex);
        }

        if (response.IsSuccessStatusCode)
            return response;

        var detail = await response.Content.ReadAsStringAsync(cancellationToken);
        var status = response.StatusCode;
        response.Dispose();
        throw Translate(new OpenAiApiException(status, detail));
    }

    private AiServiceException Translate(Exception ex)
    {
        var kind = OpenAiHttp.Classify(ex);
        _logger.LogError(ex, "Voice provider call failed ({Kind})", kind);
        return new AiServiceException(kind, ex);
    }
}

/// <summary>No speech service configured: the page keeps the browser's voice.</summary>
public sealed class UnavailableVoiceService : IVoiceService
{
    public bool CanSpeak => false;

    public bool CanTranscribe => false;

    public Task<Stream> SpeakAsync(string text, CancellationToken cancellationToken = default) =>
        throw new AiServiceException(AiErrorKind.NotConfigured);

    public Task<string> TranscribeAsync(
        Stream audio, string fileName, string contentType, CancellationToken cancellationToken = default) =>
        throw new AiServiceException(AiErrorKind.NotConfigured);
}
