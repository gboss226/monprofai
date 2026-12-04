using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Infrastructure.Ai;
using Xunit;

namespace MonProfAI.Tests.Ai;

public class OpenAiVoiceServiceTests
{
    private static OpenAiVoiceService Service(FakeAnthropicHandler handler, string? key = "sk-test") =>
        new(key, new AiOptions(), NullLogger<OpenAiVoiceService>.Instance, new HttpClient(handler));

    [Fact]
    public async Task SpeakAsync_ReturnsTheAudioOfTheSentence()
    {
        var handler = new FakeAnthropicHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([0xFF, 0xF3, 0x01]),
        }));

        await using var audio = await Service(handler).SpeakAsync("Bonjour Lina.");
        using var copy = new MemoryStream();
        await audio.CopyToAsync(copy);

        Assert.Equal(new byte[] { 0xFF, 0xF3, 0x01 }, copy.ToArray());
        Assert.EndsWith("/audio/speech", handler.Requests.Single().RequestUri!.AbsolutePath);
        var body = JsonNode.Parse(handler.Bodies.Single())!;
        Assert.Equal("Bonjour Lina.", body["input"]!.GetValue<string>());
        Assert.Equal("mp3", body["response_format"]!.GetValue<string>());
        Assert.False(string.IsNullOrWhiteSpace(body["voice"]!.GetValue<string>()));
    }

    [Fact]
    public async Task TranscribeAsync_SendsFrenchAudioAndReturnsTheText()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK, """{"text":"  c'est le point moins un deux "}""");

        var text = await Service(handler).TranscribeAsync(new MemoryStream([1, 2, 3]), "parole.webm", "audio/webm");

        Assert.Equal("c'est le point moins un deux", text);
        Assert.EndsWith("/audio/transcriptions", handler.Requests.Single().RequestUri!.AbsolutePath);
        Assert.Contains("name=language", handler.Bodies.Single());
        Assert.Contains("parole.webm", handler.Bodies.Single());
    }

    [Fact]
    public async Task Errors_BecomeStudentSafeErrors()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.TooManyRequests, """{"error":{"message":"quota"}}""");

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => Service(handler).SpeakAsync("Bonjour"));

        Assert.Equal(AiErrorKind.QuotaExceeded, ex.Kind);
    }

    [Fact]
    public async Task NoKey_IsUnavailable()
    {
        var handler = FakeAnthropicHandler.Streaming("unused");
        var service = Service(handler, key: null);

        Assert.False(service.CanSpeak);
        Assert.False(service.CanTranscribe);
        var ex = await Assert.ThrowsAsync<AiServiceException>(() => service.SpeakAsync("Bonjour"));
        Assert.Equal(AiErrorKind.NotConfigured, ex.Kind);
        Assert.Empty(handler.Requests);
    }
}
