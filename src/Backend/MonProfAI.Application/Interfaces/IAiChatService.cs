namespace MonProfAI.Application.Interfaces;

/// <summary>
/// Provider-agnostic access to a chat model. Implementations live in Infrastructure (one per provider)
/// and must translate every provider failure into an <see cref="AiServiceException"/>.
/// </summary>
public interface IAiChatService
{
    /// <summary>Streams the model's answer as text chunks, in order.</summary>
    /// <exception cref="AiServiceException">The provider failed, timed out, refused or answered badly.</exception>
    IAsyncEnumerable<string> StreamReplyAsync(AiChatRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs the model with tools until it stops calling them (or <paramref name="maxSteps"/> model calls are used).
    /// Streams its text as it comes and, for every tool call, runs <paramref name="executeTool"/> and reports the
    /// outcome, in the order the model produced them. The provider keeps whatever it needs to continue between
    /// steps (e.g. reasoning blocks): callers only see text and tool calls.
    /// </summary>
    /// <exception cref="AiServiceException">The provider failed, timed out, refused or answered badly.</exception>
    IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
        AiChatRequest request,
        IReadOnlyList<AiTool> tools,
        AiToolExecutor executeTool,
        int maxSteps = 8,
        CancellationToken cancellationToken = default)
        => TextOnly(StreamReplyAsync(request, cancellationToken));

    /// <summary>Fallback for providers (or test doubles) without tool support: the plain text answer, no tool call.</summary>
    private static async IAsyncEnumerable<AiAgentEvent> TextOnly(IAsyncEnumerable<string> chunks)
    {
        await foreach (var chunk in chunks)
            yield return new AiTextDelta(chunk);
    }
}

/// <summary>A tool the model may call.</summary>
/// <param name="InputSchema">JSON Schema of the input (an object schema).</param>
public sealed record AiTool(string Name, string Description, System.Text.Json.JsonElement InputSchema);

/// <summary>Runs one tool call. Must not throw for a bad input: return an error outcome the model can read.</summary>
public delegate Task<AiToolOutcome> AiToolExecutor(
    string name, System.Text.Json.JsonElement input, CancellationToken cancellationToken);

/// <param name="Content">What the model is told back.</param>
/// <param name="IsError">The call was refused or invalid; the model should adapt.</param>
/// <param name="Payload">Data for the caller of the agent (e.g. a board action for the page), never sent to the model.</param>
public sealed record AiToolOutcome(string Content, bool IsError = false, object? Payload = null);

public abstract record AiAgentEvent;

/// <summary>A piece of the model's visible text.</summary>
public sealed record AiTextDelta(string Text) : AiAgentEvent;

/// <summary>A tool call the model made, once executed.</summary>
public sealed record AiToolCalled(string Name, System.Text.Json.JsonElement Input, AiToolOutcome Outcome) : AiAgentEvent;

public enum AiChatRole
{
    User,
    Assistant,
}

/// <param name="Images">Pictures sent with the text (student messages only), e.g. a photo of an exercise.</param>
public sealed record AiChatMessage(AiChatRole Role, string Content, IReadOnlyList<AiImage>? Images = null);

/// <param name="MediaType">"image/jpeg", "image/png", "image/webp" or "image/gif".</param>
public sealed record AiImage(string MediaType, byte[] Data)
{
    public static readonly IReadOnlySet<string> SupportedMediaTypes =
        new HashSet<string> { "image/jpeg", "image/png", "image/webp", "image/gif" };
}

/// <param name="SystemPrompt">Instructions for the model, never shown to the student.</param>
/// <param name="Messages">Conversation so far, oldest first, ending with the student's new message.</param>
public sealed record AiChatRequest(string SystemPrompt, IReadOnlyList<AiChatMessage> Messages);

public enum AiErrorKind
{
    /// <summary>No API key or an invalid one: a server configuration problem.</summary>
    NotConfigured,
    Timeout,
    /// <summary>The provider's rate limit or spending quota is exhausted.</summary>
    QuotaExceeded,
    /// <summary>Provider down, overloaded, or unreachable.</summary>
    Unavailable,
    /// <summary>The provider answered, but with nothing usable (malformed stream, empty or cut-off answer).</summary>
    InvalidResponse,
    /// <summary>The model declined to answer.</summary>
    Refused,
}

/// <summary>A failure of the AI provider, with a message safe to show to a student.</summary>
public sealed class AiServiceException : Exception
{
    public AiServiceException(AiErrorKind kind, Exception? innerException = null)
        : base($"AI provider error: {kind}", innerException)
    {
        Kind = kind;
    }

    public AiErrorKind Kind { get; }

    /// <summary>French message for the student. Never contains provider details.</summary>
    public string StudentMessage => Kind switch
    {
        AiErrorKind.Timeout =>
            "Ton professeur IA met trop de temps à répondre. Réessaie dans quelques instants.",
        AiErrorKind.QuotaExceeded =>
            "Ton professeur IA reçoit trop de questions en ce moment. Réessaie dans quelques minutes.",
        AiErrorKind.InvalidResponse =>
            "La réponse de ton professeur IA n'a pas pu être lue. Repose ta question.",
        AiErrorKind.Refused =>
            "Ton professeur IA ne peut pas répondre à cette question. Essaie de la formuler autrement.",
        _ =>
            "Ton professeur IA n'est pas disponible pour le moment. Réessaie plus tard.",
    };
}
