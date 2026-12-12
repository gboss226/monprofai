using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Infrastructure.Ai;
using Xunit;

namespace MonProfAI.Tests.Ai;

public class OpenAiChatServiceTests
{
    private static readonly AiChatRequest Request = new("Tu es un prof.", [new AiChatMessage(AiChatRole.User, "Bonjour")]);

    private static readonly AiTool Point = new("dessiner_point", "Place un point", JsonDocument.Parse(
        """{"type":"object","properties":{"nom":{"type":"string"},"x":{"type":"number"},"y":{"type":"number"}},"required":["nom","x","y"]}""").RootElement);

    private static OpenAiChatService Service(FakeAnthropicHandler handler, string? key = "sk-test") =>
        new(key, new AiOptions(), NullLogger<OpenAiChatService>.Instance, new HttpClient(handler));

    /// <summary>A Responses API event stream.</summary>
    private static string Sse(params object[] events)
    {
        var sb = new StringBuilder();
        foreach (var e in events)
        {
            var json = JsonSerializer.Serialize(e);
            var type = JsonNode.Parse(json)!["type"]!.GetValue<string>();
            sb.Append($"event: {type}\ndata: {json}\n\n");
        }
        return sb.ToString();
    }

    private static object Text(string delta) => new { type = "response.output_text.delta", delta };

    private static object Done(object item) => new { type = "response.output_item.done", item };

    private static object Message(string text) => new
    {
        type = "message", id = "msg_1", role = "assistant", status = "completed",
        content = new[] { new { type = "output_text", text } },
    };

    private static object Reasoning() => new { type = "reasoning", id = "rs_1", encrypted_content = "secret", summary = Array.Empty<object>() };

    private static object Call(string callId, string arguments) => new
    {
        type = "function_call", id = "fc_" + callId, call_id = callId, name = "dessiner_point", arguments,
    };

    private static object Completed() => new { type = "response.completed", response = new { status = "completed" } };

    private static HttpResponseMessage Stream(string sse) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(sse, Encoding.UTF8, "text/event-stream"),
    };

    [Fact]
    public async Task StreamReplyAsync_StreamsTheText()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK,
            Sse(Text("Bon"), Text("jour !"), Done(Message("Bonjour !")), Completed()), "text/event-stream");

        var chunks = new List<string>();
        await foreach (var chunk in Service(handler).StreamReplyAsync(Request))
            chunks.Add(chunk);

        Assert.Equal(["Bon", "jour !"], chunks);
        var body = JsonNode.Parse(handler.Bodies.Single())!;
        Assert.Equal("Tu es un prof.", body["instructions"]!.GetValue<string>());
        Assert.False(body["store"]!.GetValue<bool>());
        Assert.True(body["stream"]!.GetValue<bool>());
        Assert.Equal("Bonjour", body["input"]![0]!["content"]!.GetValue<string>());
        Assert.Equal("Bearer sk-test", handler.Requests.Single().Headers.Authorization!.ToString());
        Assert.EndsWith("/responses", handler.Requests.Single().RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task RunAgentAsync_RunsToolsAndReplaysTheTurnWithItsReasoning()
    {
        var step = 0;
        var handler = new FakeAnthropicHandler((_, _) => Task.FromResult(Stream(step++ == 0
            ? Sse(Done(Reasoning()), Text("Je place A."), Done(Message("Je place A.")),
                Done(Call("call_1", """{"nom":"A","x":1,"y":2}""")), Completed())
            : Sse(Text("Voilà."), Done(Message("Voilà.")), Completed()))));

        var executed = new List<string>();
        Task<AiToolOutcome> Execute(string name, JsonElement input, CancellationToken ct)
        {
            executed.Add($"{name}:{input.GetProperty("nom").GetString()}");
            return Task.FromResult(new AiToolOutcome("Point A placé.", Payload: "board"));
        }

        var events = new List<AiAgentEvent>();
        await foreach (var e in Service(handler).RunAgentAsync(Request, [Point], Execute))
            events.Add(e);

        Assert.Equal(["dessiner_point:A"], executed);
        Assert.Collection(events,
            e => Assert.Equal("Je place A.", Assert.IsType<AiTextDelta>(e).Text),
            e => Assert.Equal("board", Assert.IsType<AiToolCalled>(e).Outcome.Payload),
            e => Assert.Equal("Voilà.", Assert.IsType<AiTextDelta>(e).Text));

        // The tool is declared as a function, and the second call replays the first answer then the result.
        var first = JsonNode.Parse(handler.Bodies[0])!;
        Assert.Equal("dessiner_point", first["tools"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("reasoning.encrypted_content", first["include"]![0]!.GetValue<string>());

        var input = JsonNode.Parse(handler.Bodies[1])!["input"]!.AsArray();
        Assert.Equal(["message?", "reasoning", "message", "function_call", "function_call_output"],
            input.Select(i => i!["type"]?.GetValue<string>() ?? "message?"));
        Assert.Equal("secret", input[1]!["encrypted_content"]!.GetValue<string>());
        Assert.Equal("call_1", input[4]!["call_id"]!.GetValue<string>());
        Assert.Equal("Point A placé.", input[4]!["output"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunAgentAsync_SendsImagesBeforeTheText()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK, Sse(Text("Je vois."), Completed()), "text/event-stream");
        var request = new AiChatRequest("prof", [new AiChatMessage(AiChatRole.User, "Regarde",
            [new AiImage("image/png", [1, 2, 3])])]);

        await foreach (var _ in Service(handler).RunAgentAsync(request, [], (_, _, _) => throw new InvalidOperationException()))
        {
        }

        var content = JsonNode.Parse(handler.Bodies.Single())!["input"]![0]!["content"]!.AsArray();
        Assert.Equal("input_image", content[0]!["type"]!.GetValue<string>());
        Assert.Equal("data:image/png;base64,AQID", content[0]!["image_url"]!.GetValue<string>());
        Assert.Equal("input_text", content[1]!["type"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, AiErrorKind.NotConfigured)]
    [InlineData(HttpStatusCode.TooManyRequests, AiErrorKind.QuotaExceeded)]
    [InlineData(HttpStatusCode.InternalServerError, AiErrorKind.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, AiErrorKind.InvalidResponse)]
    public async Task HttpErrors_BecomeStudentSafeErrors(HttpStatusCode status, AiErrorKind expected)
    {
        var handler = FakeAnthropicHandler.Returning(status, """{"error":{"message":"simulated"}}""");

        var ex = await Assert.ThrowsAsync<AiServiceException>(async () =>
        {
            await foreach (var _ in Service(handler).StreamReplyAsync(Request))
            {
            }
        });

        Assert.Equal(expected, ex.Kind);
    }

    [Fact]
    public async Task NoKey_IsNotConfigured()
    {
        var handler = FakeAnthropicHandler.Streaming("unused");

        var ex = await Assert.ThrowsAsync<AiServiceException>(async () =>
        {
            await foreach (var _ in Service(handler, key: null).StreamReplyAsync(Request))
            {
            }
        });

        Assert.Equal(AiErrorKind.NotConfigured, ex.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Refusal_IsReported()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK,
            Sse(new { type = "response.refusal.delta", delta = "Non." }, Completed()), "text/event-stream");

        var ex = await Assert.ThrowsAsync<AiServiceException>(async () =>
        {
            await foreach (var _ in Service(handler).StreamReplyAsync(Request))
            {
            }
        });

        Assert.Equal(AiErrorKind.Refused, ex.Kind);
    }

    [Fact]
    public async Task ErrorEventInTheStream_IsReported()
    {
        var handler = FakeAnthropicHandler.Returning(HttpStatusCode.OK,
            Sse(new { type = "error", code = "rate_limit_exceeded", message = "slow down" }), "text/event-stream");

        var ex = await Assert.ThrowsAsync<AiServiceException>(async () =>
        {
            await foreach (var _ in Service(handler).StreamReplyAsync(Request))
            {
            }
        });

        Assert.Equal(AiErrorKind.QuotaExceeded, ex.Kind);
    }
}
