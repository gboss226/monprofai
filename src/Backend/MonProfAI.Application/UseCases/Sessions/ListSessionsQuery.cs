using FluentValidation;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Application.UseCases.Home;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Sessions;

/// <param name="Title">The name he gave it, or the notion of the course, or its plan, or « Cours particulier ».</param>
/// <param name="Renamed">He named it himself.</param>
/// <param name="Summary">Paul's summary of the course (enregistrer_bilan), or the last question he asked.</param>
/// <param name="Formulas">The board as it was left: its last formulas (LaTeX).</param>
/// <param name="Plan">« Apprendre une notion · 3 étapes sur 5 », or null without a plan.</param>
public sealed record SessionDto(
    Guid ConversationId, string Title, string? Chapter, DateTime StartedAt, DateTime UpdatedAt, int Minutes,
    string? Summary, bool Summarized, IReadOnlyList<string> Formulas, int Exercises, int Succeeded, string? Plan, bool Finished,
    IReadOnlyList<string> Documents, bool Renamed = false);

/// <summary>« On avait vu quoi la dernière fois ? » : his courses with Paul, most recent first.</summary>
public sealed record ListSessionsQuery(Guid UserId, int Count = 100) : IRequest<IReadOnlyList<SessionDto>>;

public class ListSessionsQueryHandler : IRequestHandler<ListSessionsQuery, IReadOnlyList<SessionDto>>
{
    private const int MessagesRead = 200;

    private readonly IConversationRepository _conversations;
    private readonly IExerciseRepository _exercises;
    private readonly ICoursePlanRepository _plans;
    private readonly ICourseDocumentRepository _documents;
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository? _profiles;

    public ListSessionsQueryHandler(
        IConversationRepository conversations, IExerciseRepository exercises, ICoursePlanRepository plans,
        ICourseDocumentRepository documents, INotionRepository notions, ILearnerProfileRepository? profiles = null)
    {
        _profiles = profiles;
        _conversations = conversations;
        _exercises = exercises;
        _plans = plans;
        _documents = documents;
        _notions = notions;
    }

    public async Task<IReadOnlyList<SessionDto>> Handle(ListSessionsQuery request, CancellationToken ct)
    {
        var referential = await _notions.GetReferentialAsync(ct);
        var chapters = referential
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => (n.Id, Chapter: c.Title))))
            .ToDictionary(x => x.Id, x => x.Chapter);
        var subjects = referential
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => (n.Id, s.Code))))
            .ToDictionary(x => x.Id, x => x.Code);
        // Only the courses of the subject he is in.
        var profile = SubjectFocus.Current is not null && _profiles is not null ? await _profiles.GetByUserIdAsync(request.UserId) : null;

        var sessions = new List<SessionDto>();
        foreach (var course in await _conversations.ListRecentCoursesAsync(request.UserId, null, Math.Clamp(request.Count, 1, 100), ct))
        {
            var code = course.NotionId is { } id && subjects.TryGetValue(id, out var sc) ? sc : null;
            if (!SubjectFocus.Includes(profile, course.Subject, code))
                continue;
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
                course.Title ?? course.Notion?.Title ?? plan?.Title ?? "Cours particulier",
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
                documents.Select(d => d.FileName).ToList(),
                course.Title is not null));
        }
        return sessions;
    }
}

/// <summary>Renames one of his sessions; an empty title gives it back its own name (its notion or its plan).</summary>
/// <returns>False when it is not one of his.</returns>
public sealed record RenameSessionCommand(Guid UserId, Guid ConversationId, string? Title) : IRequest<bool>;

public class RenameSessionCommandValidator : AbstractValidator<RenameSessionCommand>
{
    public const int MaxTitle = 120;

    public RenameSessionCommandValidator()
    {
        RuleFor(x => x.Title)
            .Must(t => t is null || t.Trim().Length <= MaxTitle).WithMessage($"Le nom ne doit pas dépasser {MaxTitle} caractères");
    }
}

public class RenameSessionCommandHandler : IRequestHandler<RenameSessionCommand, bool>
{
    private readonly IConversationRepository _conversations;

    public RenameSessionCommandHandler(IConversationRepository conversations) => _conversations = conversations;

    public async Task<bool> Handle(RenameSessionCommand request, CancellationToken ct)
    {
        if (await _conversations.GetOwnedAsync(request.ConversationId, request.UserId, ct) is not { Mode: ConversationMode.Course })
            return false;
        var title = string.Join(' ', (request.Title ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        await _conversations.UpdateAsync(request.ConversationId, request.UserId, c => c.Title = title.Length == 0 ? null : title, ct);
        return true;
    }
}
