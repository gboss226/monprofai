using FluentValidation;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.StudyPlans;

/// <summary>
/// The study plan of the current week. Each week the plan is made again from where the student is: his mastery, where
/// his class is, what he did. What was not done comes back in the new plan, so nothing is ever « en retard ».
/// </summary>
public static class StudyPlanWeekly
{
    public sealed record Current(StudyPlan Plan, IReadOnlyDictionary<Guid, double> Mastery, IReadOnlyDictionary<Guid, ChapterStatus> Progress);

    /// <summary>
    /// His latest plan, made again first when it is from an earlier week (or when <paramref name="force"/>: his class moved
    /// on). Null when he has no plan.
    /// </summary>
    public static async Task<Current?> CurrentAsync(
        IStudyPlanRepository plans, INotionRepository notions, ILearnerProfileRepository profiles, Guid userId, DateTime nowUtc,
        CancellationToken ct, bool force = false)
    {
        var profile = await profiles.GetByUserIdAsync(userId);
        // In a subject's space: that subject's plan (none for a subject without programme).
        if (SubjectFocus.For(profile) is not null && SubjectFocus.CodeFor(profile) is null)
            return null;
        var plan = await plans.GetLatestPlanForAsync(userId, SubjectFocus.CodeFor(profile), ct);
        if (plan is null)
            return null;
        var mastery = (await notions.GetAllMasteriesAsync(userId, ct)).ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var all = await StartDiagnosticCommandHandler.AllNotionsAsync(notions, ct);
        var progress = ProgressOf(profile, all);
        if (profile is not { OnboardingCompleted: true } || (!force && !PlanWeek.IsStale(plan.CreatedAt, nowUtc)))
            return new Current(plan, mastery, progress);

        var fresh = Make(userId, plan.DiagnosticId, plan.SessionsPerWeek, plan.SessionMinutes, plan.Goal, plan.SubjectCodes, profile, all, mastery, nowUtc, out _,
            plan.NotionOrder);
        await plans.AddPlanAsync(fresh, ct);
        AttachNotions(fresh, all);
        return new Current(fresh, mastery, progress);
    }

    /// <summary>A new plan (not saved) from his mastery and where his class is.</summary>
    public static StudyPlan Make(
        Guid userId, Guid? diagnosticId, int sessionsPerWeek, int sessionMinutes, string? goal, IReadOnlyList<string> subjectCodes, Domain.Entities.LearnerProfile profile,
        IReadOnlyList<Notion> all, IReadOnlyDictionary<Guid, double> mastery, DateTime nowUtc,
        out IReadOnlyDictionary<Guid, ChapterStatus> progress, IReadOnlyList<Guid>? notionOrder = null)
    {
        progress = ProgressOf(profile, all);
        // A plan made in a subject's space is that subject's plan.
        if (subjectCodes.Count == 0 && SubjectFocus.CodeFor(profile) is { } focus)
            subjectCodes = [focus];
        var scope = StudentScope.From(profile);
        var ofLevel = StartDiagnosticCommandHandler.InSubjects(
            all.Where(n => n.Chapter.SchoolLevel == profile.SchoolLevel && scope.HasSubject(n.Chapter.Subject)).ToList(), subjectCodes);
        var sessions = StudyPlanBuilder.Build(ofLevel, all, mastery, sessionsPerWeek, progress: progress, notionOrder: notionOrder);
        var plan = new StudyPlan
        {
            UserId = userId, DiagnosticId = diagnosticId, SessionsPerWeek = sessionsPerWeek, SessionMinutes = sessionMinutes,
            Goal = goal, SubjectCodes = subjectCodes.ToList(), NotionOrder = notionOrder?.ToList() ?? new List<Guid>(), CreatedAt = nowUtc,
        };
        foreach (var s in sessions)
        {
            plan.Items.Add(new StudyPlanItem
            {
                Week = s.Week, Order = s.Order, NotionId = s.Notion.Id, Minutes = sessionMinutes, Reason = s.Reason,
                MasteryAtStart = s.MasteryAtStart,
            });
        }
        return plan;
    }

    /// <summary>After saving: the notions (with their chapter) of the items, for the DTO. Not before: EF would insert them.</summary>
    public static void AttachNotions(StudyPlan plan, IReadOnlyList<Notion> all)
    {
        var byId = all.ToDictionary(n => n.Id);
        foreach (var item in plan.Items)
            item.Notion = byId[item.NotionId];
    }

    public static IReadOnlyDictionary<Guid, ChapterStatus> ProgressOf(Domain.Entities.LearnerProfile? profile, IReadOnlyList<Notion> all) =>
        profile is null
            ? new Dictionary<Guid, ChapterStatus>()
            : ClassProgress.Of(all.Where(n => n.Chapter.SchoolLevel == profile.SchoolLevel).Select(n => n.Chapter), profile.SeenChapterIds);
}

// ---------- The chapters seen in class ----------

/// <param name="Seen">Done in class (ticked by the student).</param>
public sealed record ClassChapterDto(Guid Id, int Number, string Title, bool Seen);

public sealed record ClassSubjectDto(string Code, string Name, IReadOnlyList<ClassChapterDto> Chapters);

public sealed record ClassProgressDto(IReadOnlyList<ClassSubjectDto> Subjects);

/// <summary>His subjects with the chapters of his class, and which ones his class has already done.</summary>
public sealed record GetClassProgressQuery(Guid UserId) : IRequest<ClassProgressDto>;

public class GetClassProgressQueryHandler : IRequestHandler<GetClassProgressQuery, ClassProgressDto>
{
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;

    public GetClassProgressQueryHandler(INotionRepository notions, ILearnerProfileRepository profiles)
    {
        _notions = notions;
        _profiles = profiles;
    }

    public async Task<ClassProgressDto> Handle(GetClassProgressQuery request, CancellationToken cancellationToken)
    {
        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        if (profile is not { OnboardingCompleted: true })
            throw new ProfileRequiredException();
        return Build(await StartDiagnosticCommandHandler.LevelNotionsAsync(_notions, profile, cancellationToken), profile.SeenChapterIds);
    }

    public static ClassProgressDto Build(IReadOnlyList<Notion> ofLevel, IReadOnlyCollection<Guid> seenIds) =>
        new(ofLevel.Select(n => n.Chapter).DistinctBy(c => c.Id)
            .GroupBy(c => c.Subject.Id)
            .Select(g => new ClassSubjectDto(
                g.First().Subject.Code, g.First().Subject.Name,
                g.OrderBy(c => c.Order).Select(c => new ClassChapterDto(c.Id, c.Order, c.Title, seenIds.Contains(c.Id))).ToList()))
            .ToList());
}

/// <summary>
/// Sets the chapters his class has done in some subjects (an empty list: he does not know). The other subjects keep
/// theirs. His study plan, if he has one, is made again at once so it follows the class.
/// </summary>
public sealed record SetClassProgressCommand(Guid UserId, IReadOnlyDictionary<string, IReadOnlyList<Guid>> SeenBySubject) : IRequest<ClassProgressDto>;

public class SetClassProgressCommandValidator : AbstractValidator<SetClassProgressCommand>
{
    public SetClassProgressCommandValidator() => RuleFor(x => x.SeenBySubject).NotNull();
}

public class SetClassProgressCommandHandler : IRequestHandler<SetClassProgressCommand, ClassProgressDto>
{
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IStudyPlanRepository _plans;

    public SetClassProgressCommandHandler(INotionRepository notions, ILearnerProfileRepository profiles, IStudyPlanRepository plans)
    {
        _notions = notions;
        _profiles = profiles;
        _plans = plans;
    }

    public async Task<ClassProgressDto> Handle(SetClassProgressCommand request, CancellationToken cancellationToken)
    {
        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        if (profile is not { OnboardingCompleted: true })
            throw new ProfileRequiredException();
        var ofLevel = await StartDiagnosticCommandHandler.LevelNotionsAsync(_notions, profile, cancellationToken);
        var chapters = ofLevel.Select(n => n.Chapter).DistinctBy(c => c.Id).ToList();

        var seen = new List<Guid>(profile.SeenChapterIds);
        foreach (var (code, ids) in request.SeenBySubject)
        {
            var ofSubject = chapters.Where(c => c.Subject.Code == code).Select(c => c.Id).ToHashSet();
            if (ofSubject.Count == 0)
                continue;
            seen.RemoveAll(ofSubject.Contains);
            // Only chapters of that subject in his class.
            seen.AddRange(ids.Where(ofSubject.Contains).Distinct());
        }
        profile.SeenChapterIds = seen;
        profile.UpdatedAt = DateTime.UtcNow;
        await _profiles.UpdateAsync(profile);

        await StudyPlanWeekly.CurrentAsync(_plans, _notions, _profiles, request.UserId, DateTime.UtcNow, cancellationToken, force: true);
        return GetClassProgressQueryHandler.Build(ofLevel, seen);
    }
}

// ---------- Change the plan ----------

/// <summary>
/// The student changes his plan: the order of the notions he moved (first: first; empty: the plan decides) and his
/// rhythm. The plan of this week is made again at once from it, and keeps it the following weeks.
/// </summary>
public sealed record UpdateStudyPlanCommand(Guid UserId, IReadOnlyList<Guid> NotionOrder, int SessionsPerWeek, int SessionMinutes)
    : IRequest<StudyPlanDto?>;

public class UpdateStudyPlanCommandValidator : AbstractValidator<UpdateStudyPlanCommand>
{
    public UpdateStudyPlanCommandValidator()
    {
        RuleFor(x => x.NotionOrder).NotNull().Must(o => o.Count <= 300);
        RuleFor(x => x.SessionsPerWeek).InclusiveBetween(1, 7).WithMessage("Choisis entre 1 et 7 séances par semaine");
        RuleFor(x => x.SessionMinutes).InclusiveBetween(10, 120).WithMessage("Une séance dure entre 10 et 120 minutes");
    }
}

public class UpdateStudyPlanCommandHandler : IRequestHandler<UpdateStudyPlanCommand, StudyPlanDto?>
{
    private readonly IStudyPlanRepository _plans;
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IConversationRepository _conversations;

    public UpdateStudyPlanCommandHandler(
        IStudyPlanRepository plans, INotionRepository notions, ILearnerProfileRepository profiles, IConversationRepository conversations)
    {
        _plans = plans;
        _notions = notions;
        _profiles = profiles;
        _conversations = conversations;
    }

    /// <returns>The new plan; null when he has no plan to change.</returns>
    public async Task<StudyPlanDto?> Handle(UpdateStudyPlanCommand request, CancellationToken cancellationToken)
    {
        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        if (profile is not { OnboardingCompleted: true })
            throw new ProfileRequiredException();
        var plan = await _plans.GetLatestPlanForAsync(request.UserId, SubjectFocus.CodeFor(profile), cancellationToken);
        if (plan is null)
            return null;
        var mastery = (await _notions.GetAllMasteriesAsync(request.UserId, cancellationToken)).ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var all = await StartDiagnosticCommandHandler.AllNotionsAsync(_notions, cancellationToken);

        var fresh = StudyPlanWeekly.Make(request.UserId, plan.DiagnosticId, request.SessionsPerWeek, request.SessionMinutes, plan.Goal,
            plan.SubjectCodes, profile, all, mastery, DateTime.UtcNow, out var progress, request.NotionOrder.Distinct().ToList());
        await _plans.AddPlanAsync(fresh, cancellationToken);
        StudyPlanWeekly.AttachNotions(fresh, all);

        var followed = PlanWeek.FollowedCourses(
            await _conversations.ListForUserAsync(request.UserId, cancellationToken), PlanWeek.MondayOf(fresh.CreatedAt));
        return GetStudyPlanQueryHandler.ToDto(fresh, mastery, followed, progress);
    }
}
