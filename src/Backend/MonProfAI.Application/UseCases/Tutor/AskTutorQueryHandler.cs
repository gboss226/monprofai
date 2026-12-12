using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Board;
using MonProfAI.Application.UseCases.Conversations;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Tutor;

public class AskTutorQueryHandler : IStreamRequestHandler<AskTutorQuery, TutorStreamItem>
{
    /// <summary>
    /// Messages replayed to the model so that it keeps the thread. Older ones are dropped to bound the cost of a call;
    /// 20 messages is about ten exchanges, enough for one notion.
    /// </summary>
    public const int ContextMessages = 20;

    /// <summary>Model calls allowed for one answer (each tool round trip is one call).</summary>
    public const int MaxAgentSteps = 10;

    private readonly IAiChatService _aiChatService;
    private readonly ILearnerProfileRepository _learnerProfileRepository;
    private readonly INotionRepository _notionRepository;
    private readonly IConversationRepository _conversationRepository;
    private readonly ITutorSessionFactory _sessions;

    public AskTutorQueryHandler(
        IAiChatService aiChatService,
        ILearnerProfileRepository learnerProfileRepository,
        INotionRepository notionRepository,
        IConversationRepository conversationRepository,
        ITutorSessionFactory sessions)
    {
        _aiChatService = aiChatService;
        _learnerProfileRepository = learnerProfileRepository;
        _notionRepository = notionRepository;
        _conversationRepository = conversationRepository;
        _sessions = sessions;
    }

    public async IAsyncEnumerable<TutorStreamItem> Handle(
        AskTutorQuery request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var conversation = await _conversationRepository.GetOwnedAsync(request.ConversationId, request.UserId, cancellationToken)
                           ?? throw new ConversationNotFoundException();

        var context = await BuildContextAsync(request.UserId, conversation.NotionId, cancellationToken);
        var session = await _sessions.CreateAsync(
            conversation, context, new StudentTurn(request.Message, request.Images is { Count: > 0 }), cancellationToken);
        var history = await _conversationRepository.GetLastMessagesAsync(conversation.Id, ContextMessages, cancellationToken);
        // A document joined by this message: the model and the history say so (its text is in the prompt).
        var message = request.Documents is { Count: > 0 } documents
            ? $"{request.Message}\n\n{CourseDocuments.CourseDocumentRules.Mention(documents)}"
            : request.Message;
        var messages = ToModelMessages(history, message, request.Images);

        await _conversationRepository.AddMessageAsync(new ConversationMessage
        {
            ConversationId = conversation.Id,
            Role = MessageRole.User,
            // The pictures themselves are not kept: only a mention of them, so the history still makes sense.
            Content = request.Images is { Count: > 0 }
                ? $"{message}\n\n[{request.Images.Count} image(s) envoyée(s) au prof]"
                : message,
            CreatedAt = DateTime.UtcNow,
        }, cancellationToken);

        var answer = new StringBuilder();
        var board = new JsonArray();
        try
        {
            await foreach (var agentEvent in _aiChatService.RunAgentAsync(
                               new AiChatRequest(session.SystemPrompt, messages), session.Tools, session.ExecuteAsync,
                               MaxAgentSteps, cancellationToken))
            {
                switch (agentEvent)
                {
                    case AiTextDelta text:
                        answer.Append(text.Text);
                        yield return new TutorStreamItem(Text: text.Text);
                        break;
                    case AiToolCalled { Outcome.Payload: JsonObject action }:
                        board.Add(action.DeepClone());
                        yield return new TutorStreamItem(Board: action);
                        break;
                    case AiToolCalled { Outcome.Payload: Course.CourseEventPayload courseEvent }:
                        // Not saved with the message: exercises, hints and answers are stored in their own tables.
                        yield return new TutorStreamItem(Course: courseEvent.Data);
                        break;
                }
            }
        }
        finally
        {
            // Keep what the student saw, even if the answer was cut short (error, stop button, page closed).
            if (answer.Length > 0 || board.Count > 0)
            {
                await _conversationRepository.AddMessageAsync(new ConversationMessage
                {
                    ConversationId = conversation.Id,
                    Role = MessageRole.Assistant,
                    Content = answer.ToString(),
                    Board = board.Count > 0 ? board.ToJsonString() : null,
                    CreatedAt = DateTime.UtcNow,
                }, CancellationToken.None);
            }
        }
    }

    /// <summary>
    /// The saved history plus the new question, as the model expects it: starting with the student
    /// and alternating roles. A question left without answer (provider error) is merged with the next one.
    /// What the tutor drew is summed up in its message, so that it remembers its board.
    /// </summary>
    public static List<AiChatMessage> ToModelMessages(
        IEnumerable<ConversationMessage> history, string newMessage, IReadOnlyList<AiImage>? images = null)
    {
        var messages = new List<AiChatMessage>();
        var turns = history
            .Select(m => new AiChatMessage(
                m.Role == MessageRole.Assistant ? AiChatRole.Assistant : AiChatRole.User,
                WithBoardSummary(m)))
            .Append(new AiChatMessage(AiChatRole.User, newMessage, images is { Count: > 0 } ? images : null))
            .SkipWhile(m => m.Role == AiChatRole.Assistant);

        foreach (var turn in turns)
        {
            if (messages.Count > 0 && messages[^1].Role == turn.Role)
            {
                messages[^1] = messages[^1] with
                {
                    Content = messages[^1].Content + "\n\n" + turn.Content,
                    Images = turn.Images ?? messages[^1].Images,
                };
            }
            else
                messages.Add(turn);
        }

        return messages;
    }

    private static string WithBoardSummary(ConversationMessage message)
    {
        var summary = BoardSummary.Describe(message.Board);
        var content = message.Content.Trim();
        if (summary is null)
            return content.Length > 0 ? content : "(réponse vide)";
        return content.Length > 0 ? $"{content}\n\n{summary}" : summary;
    }

    private async Task<TutorPromptContext> BuildContextAsync(Guid userId, Guid? notionId, CancellationToken cancellationToken)
    {
        var profile = await _learnerProfileRepository.GetByUserIdAsync(userId);
        if (notionId is null)
            return new TutorPromptContext(profile, null);

        var notion = await _notionRepository.GetByIdAsync(notionId.Value, cancellationToken);
        if (notion is null)
            return new TutorPromptContext(profile, null);

        var notionIds = notion.Prerequisites.Select(p => p.PrerequisiteNotionId).Append(notion.Id).ToList();
        var masteries = await _notionRepository.GetMasteriesAsync(userId, notionIds, cancellationToken);

        return new TutorPromptContext(profile, notion, masteries.GetValueOrDefault(notion.Id), masteries);
    }
}
