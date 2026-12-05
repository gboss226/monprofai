using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Application.UseCases.Home;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Sessions;

/// <param name="Title">The notion of the course, or its plan, or « Cours particulier ».</param>
/// <param name="Summary">Paul's summary of the course (enregistrer_bilan), or the last question he asked.</param>
/// <param name="Formulas">The board as it was left: its last formulas (LaTeX).</param>
/// <param name="Plan">« Apprendre une notion · 3 étapes sur 5 », or null without a plan.</param>
public sealed record SessionDto(
    Guid ConversationId, string Title, string? Chapter, DateTime StartedAt, DateTime UpdatedAt, int Minutes,
    string? Summary, bool Summarized, IReadOnlyList<string> Formulas, int Exercises, int Succeeded, string? Plan, bool Finished,
    IReadOnlyList<string> Documents);

/// <summary>« On avait vu quoi la dernière fois ? » : his courses with Paul, most recent first.</summary>
public sealed record ListSessionsQuery(Guid UserId, int Count = 30) : IRequest<IReadOnlyList<SessionDto>>;

public class ListSessionsQueryHandler : IRequestHandler<ListSessionsQuery, IReadOnlyList<SessionDto>>
{
    private const int MessagesRead = 200;

    private readonly IConversationRepository _conversations;
    private readonly IExerciseRepository _exercises;
    private readonly ICoursePlanRepository _plans;
    private readonly ICourseDocumentRepository _documents;
    private readonly INotionRepository _notions;

    public ListSessionsQueryHandler(
        IConversationRepository conversations, IExerciseRepository exercises, ICoursePlanRepository plans,
        ICourseDocumentRepository documents, INotionRepository notions)
    {
        _conversations = conversations;
        _exercises = exercises;
        _plans = plans;
        _documents = documents;
        _notions = notions;
    }

    public async Task<IReadOnlyList<SessionDto>> Handle(ListSessionsQuery request, CancellationToken ct)
    {
        var chapters = (await _notions.GetReferentialAsync(ct))
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => (n.Id, Chapter: c.Title))))
            .ToDictionary(x => x.Id, x => x.Chapter);

        var sessions = new List<SessionDto>();
        foreach (var course in await _conversations.ListRecentCoursesAsync(request.UserId, null, Math.Clamp(request.Count, 1, 100), ct))
        {
            var messages = await _conversations.GetLastMessagesAsync(course.Id, MessagesRead, ct);
            var exercises = await _exercises.ListForConversationAsync(course.Id, request.UserId, ct);
            var plan = await _plans.GetCurrentAsync(course.Id, request.UserId, ct);
            var documents = await _documents.ListForConversationAsync(course.Id, ct);

            string? planText = null;
            if (plan is not null)
            {
                var steps = CoursePlanRules.Ordered(plan);
                var done = steps.Count(s => s.Status is PlanStepStatus.Done or PlanStepStatus.Skipped);
                planText = $"{plan.Title} · {done} étape{(done > 1 ? "s" : "")} sur {steps.Count}";
            }

            var lastTutor = messages.LastOrDefault(m => m.Role == MessageRole.Assistant)?.Content;
            sessions.Add(new SessionDto(
                course.Id,
                course.Notion?.Title ?? plan?.Title ?? "Cours particulier",
                course.NotionId is { } nid && chapters.TryGetValue(nid, out var chapter) ? chapter : null,
                course.CreatedAt,
                course.UpdatedAt,
                HomeRules.SessionMinutes(messages.Select(m => m.CreatedAt)),
                course.Summary ?? HomeRules.LastQuestion(lastTutor),
                course.Summary is not null,
                HomeRules.LastFormulas(messages.Select(m => m.Board), 4),
                exercises.Count(e => e.Result is not null),
                exercises.Count(e => e.Result is { Succeeded: true }),
                planText,
                plan is { Status: CoursePlanStatus.Done } || course.Summary is not null,
                documents.Select(d => d.FileName).ToList()));
        }
        return sessions;
    }
}
