using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Infrastructure.Ai;
using Xunit;

namespace MonProfAI.Tests.Ai;

/// <summary>Every test answers through <see cref="FakeAnthropicHandler"/>: no real API call is ever made.</summary>
public class AnthropicChatServiceTests
{
    private const string FakeKey = "sk-ant-api03-test-not-a-real-key";

    private static readonly AiChatRequest Question = new(
        "Tu es un professeur.",
        new[] { new AiChatMessage(AiChatRole.User, "C'est quoi une fraction ?") });

    private static AnthropicChatService NewService(FakeAnthropicHandler handler, int timeoutSeconds = 30) =>
        new(FakeKey, new AiOptions { TimeoutSeconds = timeoutSeconds }, NullLogger<AnthropicChatService>.Instance,
            new HttpClient(handler));

    private static async Task<List<string>> CollectAsync(IAiChatService service)
    {
        var chunks = new List<string>();
        await foreach (var chunk in service.StreamReplyAsync(Question))
            chunks.Add(chunk);
        return chunks;
    }

    [Fact]
    public async Task StreamReplyAsync_StreamsTextChunksInOrder()
    {
        var handler = FakeAnthropicHandler.Streaming("Une fraction ", "est un ", "partage.");

        var chunks = await CollectAsync(NewService(handler));

        Assert.Equal(new[] { "Une fraction ", "est un ", "partage." }, chunks);
        var request = Assert.Single(handler.Requests);
        // The key from AI_API_KEY is what authenticates the call (the SDK picks the header).
        var sentCredentials = request.Headers
            .Where(h => h.Key is "Authorization" or "x-api-key")
            .SelectMany(h => h.Value);
        Assert.Contains(sentCredentials, v => v.Contains(FakeKey));
    }

    [Fact]
    public async Task StreamReplyAsync_SendsImagesBeforeTheText()
    {
        var handler = FakeAnthropicHandler.Streaming("Calcule $x$.");
        var photo = new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 };
        var request = new AiChatRequest("Recopie.", new[]
        {
            new AiChatMessage(AiChatRole.User, "Recopie l'énoncé.", new[] { new AiImage("image/png", photo) }),
        });

        await foreach (var _ in NewService(handler).StreamReplyAsync(request)) { }

        using var body = System.Text.Json.JsonDocument.Parse(handler.Bodies.Single());
        var content = body.RootElement.GetProperty("messages")[0].GetProperty("content");
        Assert.Equal("image", content[0].GetProperty("type").GetString());
        Assert.Equal("base64", content[0].GetProperty("source").GetProperty("type").GetString());
        Assert.Equal("image/png", content[0].GetProperty("source").GetProperty("media_type").GetString());
        Assert.Equal(Convert.ToBase64String(photo), content[0].GetProperty("source").GetProperty("data").GetString());
        Assert.Equal("text", content[1].GetProperty("type").GetString());
        Assert.Equal("Recopie l'énoncé.", content[1].GetProperty("text").GetString());
    }

    private static string ToolTurnSse()
    {
        var sb = new System.Text.StringBuilder();
        void Event(string name, string data) => sb.Append($"event: {name}\ndata: {data}\n\n");
        Event("message_start", """{"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-5","content":[],"stop_reason":null,"stop_sequence":null,"usage":{"input_tokens":10,"output_tokens":1}}}""");
        Event("content_block_start", """{"type":"content_block_start","index":0,"content_block":{"type":"thinking","thinking":"","signature":""}}""");
        Event("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"thinking_delta","thinking":"Je place le point."}}""");
        Event("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"signature_delta","signature":"sig-123"}}""");
        Event("content_block_stop", """{"type":"content_block_stop","index":0}""");
        Event("content_block_start", """{"type":"content_block_start","index":1,"content_block":{"type":"text","text":""}}""");
        Event("content_block_delta", """{"type":"content_block_delta","index":1,"delta":{"type":"text_delta","text":"Voici A. "}}""");
        Event("content_block_stop", """{"type":"content_block_stop","index":1}""");
        Event("content_block_start", """{"type":"content_block_start","index":2,"content_block":{"type":"tool_use","id":"toolu_1","name":"dessiner_point","input":{}}}""");
        Event("content_block_delta", """{"type":"content_block_delta","index":2,"delta":{"type":"input_json_delta","partial_json":"{\"nom\":\"A\","}}""");
        Event("content_block_delta", """{"type":"content_block_delta","index":2,"delta":{"type":"input_json_delta","partial_json":"\"x\":1,\"y\":2}"}}""");
        Event("content_block_stop", """{"type":"content_block_stop","index":2}""");
        Event("message_delta", """{"type":"message_delta","delta":{"stop_reason":"tool_use","stop_sequence":null},"usage":{"output_tokens":20}}""");
        Event("message_stop", """{"type":"message_stop"}""");
        return sb.ToString();
    }

    [Fact]
    public async Task RunAgentAsync_RunsToolsAndReplaysTheTurnVerbatim()
    {
        var call = 0;
        var handler = new FakeAnthropicHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                ++call == 1 ? ToolTurnSse() : FakeAnthropicHandler.Sse(new[] { "Il est placé." }, "end_turn"),
                System.Text.Encoding.UTF8, "text/event-stream"),
        }));
        var executed = new List<(string Name, string Input)>();
        AiToolExecutor execute = (name, input, _) =>
        {
            executed.Add((name, input.GetRawText()));
            return Task.FromResult(new AiToolOutcome("Fait.", Payload: "action"));
        };
        var tool = new AiTool("dessiner_point", "Place un point.",
            System.Text.Json.JsonDocument.Parse("""{"type":"object","properties":{"nom":{"type":"string"}},"required":["nom"]}""").RootElement);

        var events = new List<AiAgentEvent>();
        await foreach (var e in NewService(handler).RunAgentAsync(Question, new[] { tool }, execute))
            events.Add(e);

        // Text, then the tool call (once complete), then the text of the next step.
        Assert.Equal("Voici A. ", Assert.IsType<AiTextDelta>(events[0]).Text);
        var called = Assert.IsType<AiToolCalled>(events[1]);
        Assert.Equal("dessiner_point", called.Name);
        Assert.Equal("action", called.Outcome.Payload);
        Assert.Equal("Il est placé.", Assert.IsType<AiTextDelta>(events[2]).Text);
        Assert.Equal(("dessiner_point", """{"nom":"A","x":1,"y":2}"""), Assert.Single(executed));

        // The first request declares the tool with eager input streaming.
        using var first = System.Text.Json.JsonDocument.Parse(handler.Bodies[0]);
        var declared = first.RootElement.GetProperty("tools")[0];
        Assert.Equal("dessiner_point", declared.GetProperty("name").GetString());
        Assert.True(declared.GetProperty("eager_input_streaming").GetBoolean());

        // The second request replays the whole assistant turn (reasoning and signature untouched) and the result.
        using var second = System.Text.Json.JsonDocument.Parse(handler.Bodies[1]);
        var messages = second.RootElement.GetProperty("messages");
        Assert.Equal(3, messages.GetArrayLength());
        var assistant = messages[1].GetProperty("content");
        Assert.Equal("thinking", assistant[0].GetProperty("type").GetString());
        Assert.Equal("Je place le point.", assistant[0].GetProperty("thinking").GetString());
        Assert.Equal("sig-123", assistant[0].GetProperty("signature").GetString());
        Assert.Equal("Voici A. ", assistant[1].GetProperty("text").GetString());
        Assert.Equal("toolu_1", assistant[2].GetProperty("id").GetString());
        Assert.Equal(2, assistant[2].GetProperty("input").GetProperty("y").GetInt32());
        var result = messages[2].GetProperty("content")[0];
        Assert.Equal("tool_result", result.GetProperty("type").GetString());
        Assert.Equal("toolu_1", result.GetProperty("tool_use_id").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "rate_limit_error", AiErrorKind.QuotaExceeded)]
    [InlineData(HttpStatusCode.PaymentRequired, "billing_error", AiErrorKind.QuotaExceeded)]
    [InlineData(HttpStatusCode.Unauthorized, "authentication_error", AiErrorKind.NotConfigured)]
    [InlineData(HttpStatusCode.InternalServerError, "api_error", AiErrorKind.Unavailable)]
    [InlineData((HttpStatusCode)529, "overloaded_error", AiErrorKind.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, "invalid_request_error", AiErrorKind.InvalidResponse)]
    public async Task StreamReplyAsync_MapsProviderErrors(HttpStatusCode status, string errorType, AiErrorKind expected)
    {
        var handler = FakeAnthropicHandler.Returning(status, FakeAnthropicHandler.Error(errorType));

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => CollectAsync(NewService(handler)));

        Assert.Equal(expected, ex.Kind);
        Assert.DoesNotContain(FakeKey, ex.StudentMessage);
    }

    [Fact]
    public async Task StreamReplyAsync_WhenProviderIsTooSlow_ThrowsTimeout()
    {
        var handler = new FakeAnthropicHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => CollectAsync(NewService(handler, timeoutSeconds: 1)));

        Assert.Equal(AiErrorKind.Timeout, ex.Kind);
    }

    [Fact]
    public async Task StreamReplyAsync_WhenStreamIsGarbage_ThrowsInvalidResponse()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK,
            "event: content_block_delta\ndata: {not json\n\n", "text/event-stream");

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => CollectAsync(NewService(handler)));

        Assert.Equal(AiErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task StreamReplyAsync_WhenAnswerIsEmpty_ThrowsInvalidResponse()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK,
            FakeAnthropicHandler.Sse(Array.Empty<string>(), "end_turn"), "text/event-stream");

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => CollectAsync(NewService(handler)));

        Assert.Equal(AiErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task StreamReplyAsync_WhenModelRefuses_ThrowsRefused()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK,
            FakeAnthropicHandler.Sse(Array.Empty<string>(), "refusal"), "text/event-stream");

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => CollectAsync(NewService(handler)));

        Assert.Equal(AiErrorKind.Refused, ex.Kind);
    }

    [Fact]
    public async Task StreamReplyAsync_WithoutApiKey_ThrowsNotConfiguredWithoutCallingTheApi()
    {
        var handler = FakeAnthropicHandler.Streaming("never sent");
        var service = new AnthropicChatService(null, new AiOptions(), NullLogger<AnthropicChatService>.Instance,
            new HttpClient(handler));

        var ex = await Assert.ThrowsAsync<AiServiceException>(() => CollectAsync(service));

        Assert.Equal(AiErrorKind.NotConfigured, ex.Kind);
        Assert.Empty(handler.Requests);
    }
}
