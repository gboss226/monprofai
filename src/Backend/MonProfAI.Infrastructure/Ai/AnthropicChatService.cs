using System.Runtime.CompilerServices;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Logging;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Infrastructure.Ai;

/// <summary>
/// <see cref="IAiChatService"/> backed by Claude through the official Anthropic SDK.
/// To switch provider, write another implementation and register it instead: nothing else depends on this class.
/// </summary>
public sealed class AnthropicChatService : IAiChatService
{
    private const string ServerSideFallbackBeta = "server-side-fallback-2026-07-01";

    private readonly AnthropicClient? _client;
    private readonly AiOptions _options;
    private readonly ILogger<AnthropicChatService> _logger;
    private readonly IAiUsageRecorder _usage;

    /// <param name="apiKey">Value of AI_API_KEY. When empty, every call fails with <see cref="AiErrorKind.NotConfigured"/>.</param>
    /// <param name="httpClient">Optional, for tests: lets them answer in place of the real API.</param>
    /// <param name="usage">Keeps the tokens of each answer, for the administrator's statistics.</param>
    public AnthropicChatService(
        string? apiKey, AiOptions options, ILogger<AnthropicChatService> logger, HttpClient? httpClient = null,
        IAiUsageRecorder? usage = null)
    {
        _options = options;
        _logger = logger;
        _usage = usage ?? NullAiUsageRecorder.Instance;
        if (string.IsNullOrWhiteSpace(apiKey))
            return;

        _client = httpClient is null
            ? new AnthropicClient
            {
                ApiKey = apiKey,
                Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
                MaxRetries = 2,
            }
            : new AnthropicClient
            {
                ApiKey = apiKey,
                Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
                MaxRetries = 0,
                HttpClient = httpClient,
            };
    }

    public async IAsyncEnumerable<string> StreamReplyAsync(
        AiChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (_client is null)
        {
            _logger.LogError("AI call refused: {Variable} is not set", AiOptions.ApiKeyVariable);
            throw new AiServiceException(AiErrorKind.NotConfigured);
        }

        var parameters = new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = _options.MaxTokens,
            System = request.SystemPrompt,
            Messages = request.Messages.Select(ToParam).ToList(),
            // A tutoring chat does not need deep reasoning; low effort keeps answers fast and cheap.
            OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
            // If a safety classifier declines, let the API retry on a fallback model instead of failing.
            Betas = [ServerSideFallbackBeta],
            Fallbacks = new Default(),
        };

        await using var events = _client.Beta.Messages
            .CreateStreaming(parameters, cancellationToken)
            .GetAsyncEnumerator(cancellationToken);

        var producedText = false;
        string? stopReason = null;
        var tokens = new UsageCounter(_options.Model);
        while (true)
        {
            BetaRawMessageStreamEvent streamEvent;
            try
            {
                if (!await events.MoveNextAsync())
                    break;
                streamEvent = events.Current;
            }
            catch (Exception ex) when (ex is not AiServiceException && !cancellationToken.IsCancellationRequested)
            {
                throw Translate(ex);
            }

            tokens.Read(streamEvent);
            if (streamEvent.TryPickContentBlockDelta(out var blockDelta) &&
                blockDelta.Delta.TryPickText(out var text) &&
                text.Text.Length > 0)
            {
                producedText = true;
                yield return text.Text;
            }
            else if (streamEvent.TryPickDelta(out var messageDelta) && messageDelta.Delta.StopReason is { } reason)
            {
                stopReason = reason.Raw().ToString();
            }
        }

        await _usage.RecordAsync(tokens.ToRecord());

        if (string.Equals(stopReason, "refusal", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("AI model refused to answer");
            throw new AiServiceException(AiErrorKind.Refused);
        }

        if (!producedText)
        {
            _logger.LogWarning("AI stream ended without text (stop reason: {StopReason})", stopReason);
            throw new AiServiceException(AiErrorKind.InvalidResponse);
        }
    }

    public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
        AiChatRequest request,
        IReadOnlyList<AiTool> tools,
        AiToolExecutor executeTool,
        int maxSteps = 8,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (_client is null)
        {
            _logger.LogError("AI call refused: {Variable} is not set", AiOptions.ApiKeyVariable);
            throw new AiServiceException(AiErrorKind.NotConfigured);
        }

        var toolParams = tools.Select(ToToolParam).ToList();
        // Within one turn the history only grows: each step appends the model's full answer (reasoning
        // included, verbatim) and the tool results. Earlier turns are replayed as text only, which the API accepts.
        var messages = request.Messages.Select(ToParam).ToList();
        var producedAnything = false;

        for (var step = 0; step < maxSteps; step++)
        {
            var parameters = new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = _options.MaxTokens,
                System = request.SystemPrompt,
                Messages = messages.ToList(),
                Tools = toolParams,
                OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
                Betas = [ServerSideFallbackBeta],
                Fallbacks = new Default(),
            };

            await using var events = _client.Beta.Messages
                .CreateStreaming(parameters, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);

            var blocks = new SortedDictionary<long, StreamedBlock>();
            var toolResults = new List<BetaContentBlockParam>();
            string? stopReason = null;
            var tokens = new UsageCounter(_options.Model);

            while (true)
            {
                BetaRawMessageStreamEvent streamEvent;
                try
                {
                    if (!await events.MoveNextAsync())
                        break;
                    streamEvent = events.Current;
                }
                catch (Exception ex) when (ex is not AiServiceException && !cancellationToken.IsCancellationRequested)
                {
                    throw Translate(ex);
                }

                tokens.Read(streamEvent);
                if (streamEvent.TryPickContentBlockStart(out var start))
                {
                    blocks[start.Index] = StreamedBlock.From(start.ContentBlock);
                }
                else if (streamEvent.TryPickContentBlockDelta(out var blockDelta)
                         && blocks.TryGetValue(blockDelta.Index, out var block))
                {
                    var delta = blockDelta.Delta;
                    if (delta.TryPickText(out var text) && text.Text.Length > 0)
                    {
                        block.Text.Append(text.Text);
                        producedAnything = true;
                        yield return new AiTextDelta(text.Text);
                    }
                    else if (delta.TryPickThinking(out var thinking))
                        block.Thinking.Append(thinking.Thinking);
                    else if (delta.TryPickSignature(out var signature))
                        block.Signature = signature.Signature;
                    else if (delta.TryPickInputJson(out var json))
                        block.Json.Append(json.PartialJson);
                }
                else if (streamEvent.TryPickContentBlockStop(out var stop)
                         && blocks.TryGetValue(stop.Index, out var stopped) && stopped.Kind == BlockKind.ToolUse)
                {
                    // Run the tool as soon as its call is complete, so its effect shows while the model goes on.
                    var input = stopped.ParseInput();
                    var outcome = input is { } parsed
                        ? await executeTool(stopped.ToolName!, parsed, cancellationToken)
                        : new AiToolOutcome("Entrée illisible : renvoie un objet JSON complet.", IsError: true);
                    producedAnything = true;
                    yield return new AiToolCalled(stopped.ToolName!, input ?? default, outcome);
                    toolResults.Add(new BetaToolResultBlockParam
                    {
                        ToolUseID = stopped.ToolId!,
                        Content = outcome.Content,
                        IsError = outcome.IsError,
                    });
                }
                else if (streamEvent.TryPickDelta(out var messageDelta) && messageDelta.Delta.StopReason is { } reason)
                {
                    stopReason = reason.Raw().ToString();
                }
            }

            await _usage.RecordAsync(tokens.ToRecord());

            if (string.Equals(stopReason, "refusal", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("AI model refused to answer");
                throw new AiServiceException(AiErrorKind.Refused);
            }

            if (!string.Equals(stopReason, "tool_use", StringComparison.OrdinalIgnoreCase) || toolResults.Count == 0)
                break;

            messages.Add(new BetaAssistantMessageParam { Content = blocks.Values.Select(b => b.ToParam()).ToList() });
            messages.Add(new BetaUserMessageParam { Content = toolResults });
        }

        if (!producedAnything)
        {
            _logger.LogWarning("AI agent produced neither text nor tool call");
            throw new AiServiceException(AiErrorKind.InvalidResponse);
        }
    }

    /// <summary>The tokens of one model call, from its stream: input on message start, output on the last delta.</summary>
    private sealed class UsageCounter(string model)
    {
        private string _model = model;
        private long _input, _cacheRead, _cacheWrite, _output;

        public void Read(BetaRawMessageStreamEvent streamEvent)
        {
            if (streamEvent.TryPickStart(out var start))
            {
                var message = start.Message;
                if (message.Model.Raw().ToString() is { Length: > 0 } answered)
                    _model = answered;
                _input = message.Usage.InputTokens;
                _cacheRead = message.Usage.CacheReadInputTokens ?? 0;
                _cacheWrite = message.Usage.CacheCreationInputTokens ?? 0;
                _output = message.Usage.OutputTokens;
            }
            else if (streamEvent.TryPickDelta(out var delta))
            {
                // Counts on message_delta are cumulative for the whole message.
                var usage = delta.Usage;
                _output = Math.Max(_output, usage.OutputTokens);
                _input = Math.Max(_input, usage.InputTokens ?? 0);
                _cacheRead = Math.Max(_cacheRead, usage.CacheReadInputTokens ?? 0);
                _cacheWrite = Math.Max(_cacheWrite, usage.CacheCreationInputTokens ?? 0);
            }
        }

        public AiUsageRecord ToRecord() =>
            new("anthropic", _model, Domain.Entities.AiUsageKind.Chat, _input, _cacheRead, _cacheWrite, _output);
    }

    private static BetaToolUnion ToToolParam(AiTool tool)
    {
        var properties = new Dictionary<string, System.Text.Json.JsonElement>();
        if (tool.InputSchema.TryGetProperty("properties", out var props))
        {
            foreach (var property in props.EnumerateObject())
                properties[property.Name] = property.Value.Clone();
        }
        var required = tool.InputSchema.TryGetProperty("required", out var req)
            ? req.EnumerateArray().Select(r => r.GetString()!).ToList()
            : new List<string>();

        return new BetaTool
        {
            Name = tool.Name,
            Description = tool.Description,
            InputSchema = new() { Properties = properties, Required = required },
            // Stream tool inputs as they are written: drawings appear without waiting for the server to buffer.
            // The input is then not validated by the API; ParseInput and the executors check it.
            EagerInputStreaming = true,
        };
    }

    private enum BlockKind { Text, Thinking, RedactedThinking, ToolUse, Other }

    /// <summary>A content block rebuilt from stream events, to be replayed verbatim in the next step.</summary>
    private sealed class StreamedBlock
    {
        public BlockKind Kind { get; private init; }
        public System.Text.StringBuilder Text { get; } = new();
        public System.Text.StringBuilder Thinking { get; } = new();
        public System.Text.StringBuilder Json { get; } = new();
        public string? Signature { get; set; }
        public string? RedactedData { get; private init; }
        public string? ToolId { get; private init; }
        public string? ToolName { get; private init; }

        public static StreamedBlock From(ContentBlock content)
        {
            switch (content.Value)
            {
                case BetaTextBlock text:
                {
                    var block = new StreamedBlock { Kind = BlockKind.Text };
                    block.Text.Append(text.Text);
                    return block;
                }
                case BetaThinkingBlock thinking:
                {
                    var block = new StreamedBlock { Kind = BlockKind.Thinking, Signature = thinking.Signature };
                    block.Thinking.Append(thinking.Thinking);
                    return block;
                }
                case BetaRedactedThinkingBlock redacted:
                    return new StreamedBlock { Kind = BlockKind.RedactedThinking, RedactedData = redacted.Data };
                case BetaToolUseBlock toolUse:
                    return new StreamedBlock { Kind = BlockKind.ToolUse, ToolId = toolUse.ID, ToolName = toolUse.Name };
                default:
                    return new StreamedBlock { Kind = BlockKind.Other };
            }
        }

        public System.Text.Json.JsonElement? ParseInput()
        {
            var raw = Json.Length == 0 ? "{}" : Json.ToString();
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(raw);
                return doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object ? doc.RootElement.Clone() : null;
            }
            catch (System.Text.Json.JsonException)
            {
                return null; // cut short (max tokens) or malformed
            }
        }

        public BetaContentBlockParam ToParam() => Kind switch
        {
            BlockKind.Thinking => new BetaThinkingBlockParam { Thinking = Thinking.ToString(), Signature = Signature ?? "" },
            BlockKind.RedactedThinking => new BetaRedactedThinkingBlockParam { Data = RedactedData! },
            BlockKind.ToolUse => new BetaToolUseBlockParam
            {
                ID = ToolId!,
                Name = ToolName!,
                Input = ToDictionary(ParseInput()),
            },
            _ => new BetaTextBlockParam { Text = Text.ToString() },
        };

        private static Dictionary<string, System.Text.Json.JsonElement> ToDictionary(System.Text.Json.JsonElement? input) =>
            input is { } obj
                ? obj.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone())
                : new Dictionary<string, System.Text.Json.JsonElement>();
    }

    private static BetaMessageParam ToParam(AiChatMessage message)
    {
        if (message.Role == AiChatRole.Assistant)
            return new BetaAssistantMessageParam { Content = message.Content };
        if (message.Images is not { Count: > 0 } images)
            return new BetaUserMessageParam { Content = message.Content };

        // Images first, then the text that refers to them.
        var blocks = new List<BetaContentBlockParam>();
        foreach (var image in images)
        {
            blocks.Add(new BetaImageBlockParam
            {
                Source = new BetaBase64ImageSource
                {
                    Data = Convert.ToBase64String(image.Data),
                    MediaType = image.MediaType,
                },
            });
        }
        blocks.Add(new BetaTextBlockParam { Text = message.Content });
        return new BetaUserMessageParam { Content = blocks };
    }

    private AiServiceException Translate(Exception ex)
    {
        var kind = ex switch
        {
            AnthropicRateLimitException => AiErrorKind.QuotaExceeded,
            AnthropicUnauthorizedException => AiErrorKind.NotConfigured,
            Anthropic5xxException => AiErrorKind.Unavailable,
            AnthropicApiException { StatusCode: (System.Net.HttpStatusCode)402 } => AiErrorKind.QuotaExceeded,
            AnthropicApiException { StatusCode: System.Net.HttpStatusCode.Forbidden } => AiErrorKind.NotConfigured,
            AnthropicApiException => AiErrorKind.InvalidResponse,
            AnthropicSseException => AiErrorKind.InvalidResponse,
            AnthropicInvalidDataException => AiErrorKind.InvalidResponse,
            System.Text.Json.JsonException => AiErrorKind.InvalidResponse,
            TimeoutException or TaskCanceledException or OperationCanceledException => AiErrorKind.Timeout,
            AnthropicIOException or HttpRequestException => AiErrorKind.Unavailable,
            _ => AiErrorKind.Unavailable,
        };

        _logger.LogError(ex, "AI provider call failed ({Kind})", kind);
        return new AiServiceException(kind, ex);
    }
}
