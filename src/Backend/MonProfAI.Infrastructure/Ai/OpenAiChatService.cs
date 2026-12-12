using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Infrastructure.Ai;

/// <summary>
/// <see cref="IAiChatService"/> backed by OpenAI's Responses API (streamed, with reasoning, function calling and
/// images), called over plain HTTP. The Responses API is required: Chat Completions refuses tools with reasoning. Same contract as <see cref="AnthropicChatService"/>: the tutor does not know which one runs.
/// </summary>
public sealed class OpenAiChatService : IAiChatService
{
    private readonly HttpClient? _http;
    private readonly AiOptions _options;
    private readonly ILogger<OpenAiChatService> _logger;
    private readonly IAiUsageRecorder _usage;

    /// <param name="apiKey">Value of OPENAI_API_KEY. When empty, every call fails with <see cref="AiErrorKind.NotConfigured"/>.</param>
    /// <param name="httpClient">Optional, for tests: lets them answer in place of the real API.</param>
    /// <param name="usage">Keeps the tokens of each answer, for the administrator's statistics.</param>
    public OpenAiChatService(
        string? apiKey, AiOptions options, ILogger<OpenAiChatService> logger, HttpClient? httpClient = null,
        IAiUsageRecorder? usage = null)
    {
        _options = options;
        _logger = logger;
        _usage = usage ?? NullAiUsageRecorder.Instance;
        if (string.IsNullOrWhiteSpace(apiKey))
            return;

        _http = OpenAiHttp.Create(apiKey, options, httpClient);
    }

    public async IAsyncEnumerable<string> StreamReplyAsync(
        AiChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in RunAgentAsync(request, [], NoTools, 1, cancellationToken))
        {
            if (item is AiTextDelta text)
                yield return text.Text;
        }
    }

    public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
        AiChatRequest request,
        IReadOnlyList<AiTool> tools,
        AiToolExecutor executeTool,
        int maxSteps = 8,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (_http is null)
        {
            _logger.LogError("AI call refused: {Variable} is not set", AiOptions.OpenAiKeyVariable);
            throw new AiServiceException(AiErrorKind.NotConfigured);
        }

        var toolParams = tools.Count == 0 ? null : new JsonArray(tools.Select(ToToolParam).ToArray<JsonNode?>());
        // Within one turn the input only grows: each step appends the model's output items verbatim (its encrypted
        // reasoning included, so it keeps its train of thought) and one result per function call.
        var input = new JsonArray();
        foreach (var message in request.Messages)
            input.Add(ToParam(message));

        var producedAnything = false;
        for (var step = 0; step < maxSteps; step++)
        {
            var body = new JsonObject
            {
                ["model"] = _options.OpenAi.Model,
                ["instructions"] = request.SystemPrompt,
                ["input"] = input.DeepClone(),
                ["stream"] = true,
                // Nothing is kept on OpenAI's side; the reasoning comes back encrypted to be replayed.
                ["store"] = false,
                ["include"] = new JsonArray("reasoning.encrypted_content"),
                ["max_output_tokens"] = _options.MaxTokens,
            };
            if (!string.IsNullOrWhiteSpace(_options.OpenAi.ReasoningEffort))
                body["reasoning"] = new JsonObject { ["effort"] = _options.OpenAi.ReasoningEffort };
            if (toolParams is not null)
                body["tools"] = toolParams.DeepClone();

            using var response = await SendAsync(body, cancellationToken);
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            var outputItems = new List<JsonNode>();
            var results = new List<JsonObject>();
            string? incompleteReason = null;
            var refused = false;

            while (true)
            {
                string? data;
                try
                {
                    data = await ReadEventAsync(reader, cancellationToken);
                }
                catch (Exception ex) when (ex is not AiServiceException && !cancellationToken.IsCancellationRequested)
                {
                    throw Translate(ex);
                }

                if (data is null || data == "[DONE]")
                    break;

                JsonNode? evt;
                try
                {
                    evt = JsonNode.Parse(data);
                }
                catch (JsonException ex)
                {
                    throw Translate(ex);
                }

                switch (evt?["type"]?.GetValue<string>())
                {
                    case "response.output_text.delta":
                        if (evt["delta"]?.GetValue<string>() is { Length: > 0 } delta)
                        {
                            producedAnything = true;
                            yield return new AiTextDelta(delta);
                        }
                        break;

                    case "response.refusal.delta":
                        refused = true;
                        break;

                    case "response.output_item.done" when evt["item"] is JsonObject item:
                        outputItems.Add(item.DeepClone());
                        if (item["type"]?.GetValue<string>() == "function_call")
                        {
                            // Run the tool as soon as its call is complete, so its effect shows while the model goes on.
                            var called = await ExecuteAsync(item, executeTool, results, cancellationToken);
                            producedAnything = true;
                            yield return called;
                        }
                        else if (item["content"] is JsonArray parts && parts.Any(p => p?["type"]?.GetValue<string>() == "refusal"))
                        {
                            refused = true;
                        }
                        break;

                    case "response.completed" when evt["response"] is JsonObject completed:
                        await _usage.RecordAsync(ToUsage(completed));
                        break;

                    case "response.incomplete":
                        if (evt["response"] is JsonObject cut)
                            await _usage.RecordAsync(ToUsage(cut));
                        incompleteReason = evt["response"]?["incomplete_details"]?["reason"]?.GetValue<string>() ?? "incomplete";
                        break;

                    case "response.failed":
                        throw Translate(new OpenAiApiException(
                            HttpStatusCode.InternalServerError, evt["response"]?["error"]?.ToJsonString() ?? data));

                    case "error":
                        throw Translate(new OpenAiApiException(ErrorStatus(evt), data));
                }
            }

            if (refused || incompleteReason == "content_filter")
            {
                _logger.LogWarning("AI model refused to answer ({Reason})", incompleteReason ?? "refusal");
                throw new AiServiceException(AiErrorKind.Refused);
            }

            if (incompleteReason is not null)
                _logger.LogWarning("AI answer cut short ({Reason})", incompleteReason);

            if (results.Count == 0 || incompleteReason is not null)
                break;

            foreach (var item in outputItems)
                input.Add(item);
            foreach (var result in results)
                input.Add(result);
        }

        if (!producedAnything)
        {
            _logger.LogWarning("AI agent produced neither text nor tool call");
            throw new AiServiceException(AiErrorKind.InvalidResponse);
        }
    }

    /// <summary>The tokens of one response; OpenAI counts cached input inside the input tokens.</summary>
    private AiUsageRecord ToUsage(JsonObject response)
    {
        var usage = response["usage"];
        static long Read(JsonNode? node) => node is JsonValue value && value.TryGetValue<long>(out var n) ? n : 0;
        var input = Read(usage?["input_tokens"]);
        var cached = Read(usage?["input_tokens_details"]?["cached_tokens"]);
        var model = response["model"] is JsonValue m && m.TryGetValue<string>(out var answered) && answered.Length > 0
            ? answered
            : _options.OpenAi.Model;
        return new AiUsageRecord(
            "openai", model, Domain.Entities.AiUsageKind.Chat,
            InputTokens: Math.Max(0, input - cached), CacheReadTokens: cached, OutputTokens: Read(usage?["output_tokens"]));
    }

    private static Task<AiToolOutcome> NoTools(string name, JsonElement input, CancellationToken ct) =>
        Task.FromResult(new AiToolOutcome("Aucun outil disponible.", IsError: true));

    /// <summary>Status of an in-stream error event, from its code (rate limits and quota come this way too).</summary>
    private static HttpStatusCode ErrorStatus(JsonNode evt)
    {
        var code = (evt["code"] ?? evt["error"]?["code"])?.ToString() ?? "";
        if (code.Contains("rate_limit", StringComparison.OrdinalIgnoreCase)
            || code.Contains("quota", StringComparison.OrdinalIgnoreCase)
            || code.Contains("credit", StringComparison.OrdinalIgnoreCase))
            return HttpStatusCode.TooManyRequests;
        return code.Contains("server", StringComparison.OrdinalIgnoreCase)
            ? HttpStatusCode.InternalServerError
            : HttpStatusCode.BadRequest;
    }

    private static async Task<AiToolCalled> ExecuteAsync(
        JsonObject call, AiToolExecutor executeTool, List<JsonObject> results, CancellationToken cancellationToken)
    {
        var name = call["name"]?.GetValue<string>() ?? "";
        var callId = call["call_id"]?.GetValue<string>() ?? "";
        var input = ParseInput(call["arguments"]?.GetValue<string>());
        var outcome = input is { } parsed && name.Length > 0
            ? await executeTool(name, parsed, cancellationToken)
            : new AiToolOutcome("Entrée illisible : renvoie un objet JSON complet.", IsError: true);
        results.Add(new JsonObject
        {
            ["type"] = "function_call_output",
            ["call_id"] = callId,
            ["output"] = outcome.IsError ? $"Erreur : {outcome.Content}" : outcome.Content,
        });
        return new AiToolCalled(name, input ?? default, outcome);
    }

    private static JsonElement? ParseInput(string? arguments)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);
            return doc.RootElement.ValueKind == JsonValueKind.Object ? doc.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null; // cut short (max tokens) or malformed
        }
    }

    private async Task<HttpResponseMessage> SendAsync(JsonObject body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "responses")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        HttpResponseMessage response;
        try
        {
            response = await _http!.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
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

    /// <summary>Reads the next server-sent event's data, or null at the end of the stream.</summary>
    private static async Task<string?> ReadEventAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var data = new StringBuilder();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.Length == 0)
            {
                if (data.Length > 0)
                    return data.ToString();
                continue;
            }
            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                if (data.Length > 0)
                    data.Append('\n');
                data.Append(line.AsSpan(5).TrimStart());
            }
        }
        return data.Length > 0 ? data.ToString() : null;
    }

    private static JsonObject ToToolParam(AiTool tool) => new()
    {
        ["type"] = "function",
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["parameters"] = JsonNode.Parse(tool.InputSchema.GetRawText()),
        // Our schemas have optional fields, which strict mode rejects; the executors validate every input anyway.
        ["strict"] = false,
    };

    private static JsonObject ToParam(AiChatMessage message)
    {
        if (message.Role == AiChatRole.Assistant)
            return new JsonObject { ["role"] = "assistant", ["content"] = message.Content };
        if (message.Images is not { Count: > 0 } images)
            return new JsonObject { ["role"] = "user", ["content"] = message.Content };

        // Images first, then the text that refers to them.
        var parts = new JsonArray();
        foreach (var image in images)
        {
            parts.Add(new JsonObject
            {
                ["type"] = "input_image",
                ["image_url"] = $"data:{image.MediaType};base64,{Convert.ToBase64String(image.Data)}",
                ["detail"] = "high",
            });
        }
        parts.Add(new JsonObject { ["type"] = "input_text", ["text"] = message.Content });
        return new JsonObject { ["role"] = "user", ["content"] = parts };
    }

    private AiServiceException Translate(Exception ex)
    {
        var kind = OpenAiHttp.Classify(ex);
        _logger.LogError(ex, "AI provider call failed ({Kind})", kind);
        return new AiServiceException(kind, ex);
    }
}

/// <summary>An OpenAI HTTP error, with its status and body (never shown to students).</summary>
public sealed class OpenAiApiException(HttpStatusCode statusCode, string body)
    : Exception($"OpenAI API error {(int)statusCode}: {body}")
{
    public HttpStatusCode StatusCode { get; } = statusCode;
    public string Body { get; } = body;
}

/// <summary>What the OpenAI chat and voice services share: the HTTP client and the error mapping.</summary>
internal static class OpenAiHttp
{
    public static HttpClient Create(string apiKey, AiOptions options, HttpClient? httpClient)
    {
        var http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds) };
        http.BaseAddress ??= new Uri(options.OpenAi.BaseUrl.EndsWith('/') ? options.OpenAi.BaseUrl : options.OpenAi.BaseUrl + "/");
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return http;
    }

    public static AiErrorKind Classify(Exception ex) => ex switch
    {
        OpenAiApiException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden } => AiErrorKind.NotConfigured,
        OpenAiApiException { StatusCode: HttpStatusCode.TooManyRequests or HttpStatusCode.PaymentRequired } => AiErrorKind.QuotaExceeded,
        OpenAiApiException { StatusCode: >= HttpStatusCode.InternalServerError } => AiErrorKind.Unavailable,
        OpenAiApiException => AiErrorKind.InvalidResponse,
        JsonException or InvalidOperationException => AiErrorKind.InvalidResponse,
        TimeoutException or TaskCanceledException or OperationCanceledException => AiErrorKind.Timeout,
        HttpRequestException or IOException => AiErrorKind.Unavailable,
        _ => AiErrorKind.Unavailable,
    };
}
