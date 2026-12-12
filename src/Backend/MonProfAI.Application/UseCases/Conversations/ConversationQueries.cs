using FluentValidation;
using MediatR;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Conversations;

/// <summary>Thrown when a conversation does not exist or belongs to another student (indistinguishable on purpose).</summary>
public sealed class ConversationNotFoundException : Exception
{
    public ConversationNotFoundException() : base("Conversation not found") { }
}

// ---------- Open (resume or start) ----------

/// <summary>
/// Returns the conversation to write to: <paramref name="ConversationId"/> if the student owns it,
/// otherwise a new conversation about <paramref name="NotionId"/>.
/// </summary>
/// <exception cref="ConversationNotFoundException">ConversationId is not one of the student's.</exception>
/// <exception cref="ValidationException">NotionId does not exist.</exception>
/// <param name="Mode">"chat" (default) or "course", for a new conversation.</param>
/// <param name="StudentChapterId">For a new course: one of the student's own chapters, whose course material the tutor uses.</param>
public sealed record OpenConversationCommand(Guid UserId, Guid? ConversationId, Guid? NotionId, string? Mode = null, Guid? StudentChapterId = null)
    : IRequest<Guid>;

public class OpenConversationCommandHandler : IRequestHandler<OpenConversationCommand, Guid>
{
    private readonly IConversationRepository _conversations;
    private readonly INotionRepository _notions;
    private readonly IStudentChapterRepository? _chapters;

    public OpenConversationCommandHandler(IConversationRepository conversations, INotionRepository notions, IStudentChapterRepository? chapters = null)
    {
        _conversations = conversations;
        _notions = notions;
        _chapters = chapters;
    }

    public async Task<Guid> Handle(OpenConversationCommand request, CancellationToken cancellationToken)
    {
        if (request.ConversationId is { } conversationId)
        {
            var existing = await _conversations.GetOwnedAsync(conversationId, request.UserId, cancellationToken);
            return existing?.Id ?? throw new ConversationNotFoundException();
        }

        if (request.NotionId is { } notionId && await _notions.GetByIdAsync(notionId, cancellationToken) is null)
            throw new ValidationException("Cette notion n'existe pas");

        var mode = request.Mode?.ToLowerInvariant() switch
        {
            null or "" or "chat" => ConversationMode.Chat,
            "course" => ConversationMode.Course,
            _ => throw new ValidationException("Mode inconnu : choisis chat ou course"),
        };

        if (request.StudentChapterId is { } own && (mode != ConversationMode.Course || _chapters is null
                                                     || await _chapters.GetOwnedAsync(own, request.UserId, cancellationToken) is null))
            throw new ValidationException("Ce chapitre est introuvable");

        var conversation = await _conversations.CreateAsync(request.UserId, request.NotionId, mode, cancellationToken);
        var subject = SubjectFocus.Current is { } focus && focus.Length <= 100 ? focus : null;
        if (request.StudentChapterId is not null || subject is not null)
        {
            // The subject he is in: the course is listed in that subject's space.
            await _conversations.UpdateAsync(conversation.Id, request.UserId, c =>
            {
                c.StudentChapterId = request.StudentChapterId ?? c.StudentChapterId;
                c.Subject = subject;
            }, cancellationToken);
        }
        return conversation.Id;
    }
}

// ---------- List ----------

public sealed record ListConversationsQuery(Guid UserId) : IRequest<IReadOnlyList<ConversationSummaryDto>>;

/// <param name="Preview">Start of the student's first message, to recognise the conversation.</param>
/// <param name="Mode">"chat" or "course".</param>
public sealed record ConversationSummaryDto(
    Guid Id,
    Guid? NotionId,
    string? NotionTitle,
    string? ChapterTitle,
    string Preview,
    int MessageCount,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string Mode = "chat");

public class ListConversationsQueryHandler : IRequestHandler<ListConversationsQuery, IReadOnlyList<ConversationSummaryDto>>
{
    public const int PreviewLength = 90;

    private readonly IConversationRepository _conversations;

    public ListConversationsQueryHandler(IConversationRepository conversations)
    {
        _conversations = conversations;
    }

    public async Task<IReadOnlyList<ConversationSummaryDto>> Handle(
        ListConversationsQuery request, CancellationToken cancellationToken)
    {
        var summaries = await _conversations.ListForUserAsync(request.UserId, cancellationToken);
        return summaries
            .Select(s => new ConversationSummaryDto(
                s.Id, s.NotionId, s.NotionTitle, s.ChapterTitle, Truncate(s.FirstMessage),
                s.MessageCount, s.CreatedAt, s.UpdatedAt, GetConversationQueryHandler.ModeName(s.Mode)))
            .ToList();
    }

    private static string Truncate(string text)
    {
        var singleLine = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return singleLine.Length <= PreviewLength ? singleLine : singleLine[..(PreviewLength - 1)].TrimEnd() + "…";
    }
}

// ---------- Detail ----------

/// <summary>A conversation with all its messages, or null if it is not one of the student's.</summary>
public sealed record GetConversationQuery(Guid UserId, Guid ConversationId) : IRequest<ConversationDto?>;

/// <param name="Mode">"chat" or "course".</param>
public sealed record ConversationDto(
    Guid Id,
    Guid? NotionId,
    string Mode,
    DateTime CreatedAt,
    IReadOnlyList<ConversationMessageDto> Messages);

/// <param name="Role">"user" or "assistant", as in the chat API.</param>
/// <param name="Board">Whiteboard actions drawn in this message (a JSON array), replayed in order to restore the board.</param>
public sealed record ConversationMessageDto(
    Guid Id, string Role, string Content, DateTime CreatedAt, System.Text.Json.JsonElement? Board = null);

public class GetConversationQueryHandler : IRequestHandler<GetConversationQuery, ConversationDto?>
{
    private readonly IConversationRepository _conversations;

    public GetConversationQueryHandler(IConversationRepository conversations)
    {
        _conversations = conversations;
    }

    public async Task<ConversationDto?> Handle(GetConversationQuery request, CancellationToken cancellationToken)
    {
        var conversation = await _conversations.GetOwnedWithMessagesAsync(
            request.ConversationId, request.UserId, cancellationToken);
        if (conversation is null)
            return null;

        return new ConversationDto(
            conversation.Id,
            conversation.NotionId,
            ModeName(conversation.Mode),
            conversation.CreatedAt,
            conversation.Messages
                .OrderBy(m => m.CreatedAt)
                .Select(m => new ConversationMessageDto(m.Id, RoleName(m.Role), m.Content, m.CreatedAt, ParseBoard(m.Board)))
                .ToList());
    }

    public static string RoleName(MessageRole role) => role == MessageRole.Assistant ? "assistant" : "user";

    public static string ModeName(ConversationMode mode) => mode == ConversationMode.Course ? "course" : "chat";

    private static System.Text.Json.JsonElement? ParseBoard(string? board)
    {
        if (string.IsNullOrWhiteSpace(board))
            return null;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(board);
            return doc.RootElement.Clone();
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
