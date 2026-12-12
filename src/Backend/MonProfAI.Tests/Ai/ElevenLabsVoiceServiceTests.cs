using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Infrastructure.Ai;
using Xunit;

namespace MonProfAI.Tests.Ai;

public class ElevenLabsVoiceServiceTests
{
    private static ElevenLabsVoiceService Service(FakeAnthropicHandler handler, string? key = "sk_test") =>
        new(key, new AiOptions(), NullLogger<ElevenLabsVoiceService>.Instance, new HttpClient(handler));

    [Fact]
    public async Task SpeakAsync_AsksTheChosenFrenchVoice()
    {
        var handler = new FakeAnthropicHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([0xFF, 0xFB]),
        }));

        await using var audio = await Service(handler).SpeakAsync("Très bien Lina !");
        using var copy = new MemoryStream();
        await audio.CopyToAsync(copy);

        Assert.Equal(new byte[] { 0xFF, 0xFB }, copy.ToArray());
        var request = handler.Requests.Single();
        var options = new AiOptions().ElevenLabs;
        Assert.Equal($"/v1/text-to-speech/{options.VoiceId}/stream", request.RequestUri!.AbsolutePath);
        Assert.Contains("output_format=mp3_44100_128", request.RequestUri.Query);
        Assert.Equal("sk_test", request.Headers.GetValues("xi-api-key").Single());
        var body = JsonNode.Parse(handler.Bodies.Single())!;
        Assert.Equal("Très bien Lina !", body["text"]!.GetValue<string>());
        Assert.Equal(options.Model, body["model_id"]!.GetValue<string>());
        Assert.Equal("fr", body["language_code"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"detail":{"status":"invalid_api_key"}}""", AiErrorKind.NotConfigured)]
    [InlineData(HttpStatusCode.Unauthorized, """{"detail":{"status":"quota_exceeded"}}""", AiErrorKind.QuotaExceeded)]
    [InlineData(HttpStatusCode.TooManyRequests, """{"detail":{"status":"too_many_concurrent_requests"}}""", AiErrorKind.QuotaExceeded)]
    [InlineData(HttpStatusCode.InternalServerError, "{}", AiErrorKind.Unavailable)]
    public async Task Errors_BecomeStudentSafeErrors(HttpStatusCode status, string body, AiErrorKind expected)
    {
        var handler = FakeAnthropicHandler.Returning(status, body);

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => Service(handler).SpeakAsync("Bonjour"));

        Assert.Equal(expected, ex.Kind);
    }

    [Fact]
    public void SpeaksButDoesNotTranscribe()
    {
        var service = Service(FakeAnthropicHandler.Streaming("unused"));

        Assert.True(service.CanSpeak);
        Assert.False(service.CanTranscribe);
        Assert.False(Service(FakeAnthropicHandler.Streaming("unused"), key: null).CanSpeak);
    }

    [Fact]
    public async Task Combined_SpeaksWithOneServiceAndTranscribesWithTheOther()
    {
        var elevenLabs = new FakeAnthropicHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1]),
        }));
        var openAi = FakeAnthropicHandler.Returning(HttpStatusCode.OK, """{"text":"moins quatre plus trois i"}""");
        var voice = new CombinedVoiceService(
            Service(elevenLabs),
            new OpenAiVoiceService("sk-test", new AiOptions(), NullLogger<OpenAiVoiceService>.Instance, new HttpClient(openAi)));

        await using var _ = await voice.SpeakAsync("Bonjour");
        var text = await voice.TranscribeAsync(new MemoryStream([1]), "parole.webm", "audio/webm");

        Assert.True(voice.CanSpeak && voice.CanTranscribe);
        Assert.Single(elevenLabs.Requests);
        Assert.Equal("moins quatre plus trois i", text);
        Assert.EndsWith("/audio/transcriptions", openAi.Requests.Single().RequestUri!.AbsolutePath);
    }
}
