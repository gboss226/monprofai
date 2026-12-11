using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Home;
using MonProfAI.Application.UseCases.KnowledgeGraph;
using MonProfAI.Application.UseCases.Planning;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Application.UseCases.Sessions;
using MonProfAI.Application.UseCases.StudyPlans;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Parents;

// What a parent sees of a child. Every query checks the link first and answers null without one, as if the child did
// not exist. The messages exchanged with the tutor never leave through here: neither their text, nor the board, nor
// the last question asked.

public sealed record ChildDto(Guid Id, string Name, string? Level, DateTime? LastActivity);

public sealed record ListChildrenQuery(Guid ParentId) : IRequest<IReadOnlyList<ChildDto>>;

public class ListChildrenQueryHandler(
    IParentLinkRepository links, ILearnerProfileRepository profiles, IConversationRepository conversations, IExerciseRepository exercises)
    : IRequestHandler<ListChildrenQuery, IReadOnlyList<ChildDto>>
{
    public async Task<IReadOnlyList<ChildDto>> Handle(ListChildrenQuery request, CancellationToken ct)
    {
        var children = new List<ChildDto>();
        foreach (var link in await links.ListChildrenAsync(request.ParentId, ct))
        {
            var profile = await profiles.GetByUserIdAsync(link.ChildId);
            var course = (await conversations.ListForUserAsync(link.ChildId, ct)).FirstOrDefault()?.UpdatedAt;
            var exercise = (await exercises.GetRecentResultsAsync(link.ChildId, 1, ct)).FirstOrDefault()?.CompletedAt;
            children.Add(new ChildDto(
                link.ChildId, link.Child.FullName,
                profile is { OnboardingCompleted: true } ? TutorPromptBuilder.LevelLabel(profile.SchoolLevel) : null,
                course is null || exercise > course ? exercise : course));
        }
        return children;
    }
}

/// <param name="Days">Minutes per day, Monday to Sunday.</param>
public sealed record ChildWeekDto(DateOnly Monday, IReadOnlyList<WeekDayDto> Days, int TotalMinutes, string Total, int ActiveDays);

public sealed record ChildPlanSessionDto(string Title, string Chapter, int Minutes, bool Done, bool Succeeded);

/// <param name="Subjects">The subjects of the plan; empty: all of them.</param>
/// <param name="ThisWeek">The sessions planned this week.</param>
public sealed record ChildPlanDto(
    Guid Id, IReadOnlyList<string> Subjects, IReadOnlyList<ChildPlanSessionDto> ThisWeek, int Done, int Succeeded, WeekReviewDto? LastWeek);

public sealed record ChildTestDto(DateOnly Date, string Subject, string Topic);

/// <param name="From">« 3ème · Factoriser une expression » : the older notion it comes from, when known.</param>
public sealed record ChildBlockDto(Guid NotionId, string Title, string Subject, DateTime? Since, string? From);

public sealed record ChildOverviewDto(
    string Name, string? Level, IReadOnlyList<ChildWeekDto> Weeks, IReadOnlyList<ChildPlanDto> Plans,
    IReadOnlyList<ChildTestDto> Tests, IReadOnlyList<ChildBlockDto> Blocks);

/// <param name="OffsetMinutes">The browser's time-zone offset, as for the home page.</param>
public sealed record GetChildOverviewQuery(Guid ParentId, Guid ChildId, int OffsetMinutes) : IRequest<ChildOverviewDto?>;

public class GetChildOverviewQueryHandler(
    IParentLinkRepository links, ILearnerProfileRepository profiles, IConversationRepository conversations, INotionRepository notions,
    IExerciseRepository exercises, ISchoolTestRepository tests, IScheduleRepository schedule, ISender mediator)
    : IRequestHandler<GetChildOverviewQuery, ChildOverviewDto?>
{
    /// <summary>This week and the ones before it: enough to see whether he works regularly.</summary>
    public const int Weeks = 4;
    public const int MaxBlocks = 5;

    public async Task<ChildOverviewDto?> Handle(GetChildOverviewQuery request, CancellationToken ct)
    {
        if ((await links.ListChildrenAsync(request.ParentId, ct)).FirstOrDefault(l => l.ChildId == request.ChildId) is not { } link)
            return null;
        // A parent follows every subject at once, whatever the header of the request says.
        using var everySubject = SubjectFocus.Use(null);

        var childId = request.ChildId;
        var offset = Math.Clamp(request.OffsetMinutes, -14 * 60, 14 * 60);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(HomeRules.ToLocal(now, offset));
        var profile = await profiles.GetByUserIdAsync(childId);

        return new ChildOverviewDto(
            link.Child.FullName,
            profile is { OnboardingCompleted: true } ? TutorPromptBuilder.LevelLabel(profile.SchoolLevel) : null,
            await WeeksAsync(childId, today, offset, ct),
            await PlansAsync(childId, profile, ct),
            await TestsAsync(childId, today, ct),
            await BlocksAsync(childId, profile, now, ct));
    }

    private async Task<IReadOnlyList<ChildWeekDto>> WeeksAsync(Guid childId, DateOnly today, int offset, CancellationToken ct)
    {
        var first = HomeRules.WeekStart(today).AddDays(-7 * (Weeks - 1));
        var since = DateTime.SpecifyKind(first.ToDateTime(TimeOnly.MinValue).AddMinutes(offset), DateTimeKind.Utc);
        var times = await conversations.ListMessageTimesAsync(childId, since, ct);
        return Enumerable.Range(0, Weeks).Select(w =>
        {
            var monday = first.AddDays(7 * w);
            var minutes = HomeRules.MinutesPerDay(times, offset, monday);
            return new ChildWeekDto(
                monday, minutes.Select((m, i) => new WeekDayDto(monday.AddDays(i), m, monday.AddDays(i) == today)).ToList(),
                minutes.Sum(), HomeRules.Duration(minutes.Sum()), minutes.Count(m => m > 0));
        }).ToList();
    }

    /// <summary>His plan of each subject (each subject's space has its own), or the one for all of them.</summary>
    private async Task<IReadOnlyList<ChildPlanDto>> PlansAsync(Guid childId, Domain.Entities.LearnerProfile? profile, CancellationToken ct)
    {
        if (profile is not { OnboardingCompleted: true })
            return [];
        var names = (await notions.GetReferentialAsync(ct)).ToDictionary(s => s.Code, s => s.Name);
        var plans = new Dictionary<Guid, ChildPlanDto>();
        foreach (var subject in profile.StrugglingSubjects.Cast<string?>().DefaultIfEmpty(null))
        {
            using var focus = SubjectFocus.Use(subject);
            if (await mediator.Send(new GetStudyPlanQuery(childId), ct) is not { } plan || plans.ContainsKey(plan.Id))
                continue;
            var week = plan.Items.Where(i => i.Week == 1).ToList();
            plans[plan.Id] = new ChildPlanDto(
                plan.Id,
                (plan.SubjectCodes ?? []).Select(c => names.GetValueOrDefault(c, c)).ToList(),
                week.Select(i => new ChildPlanSessionDto(i.NotionTitle, i.ChapterTitle, i.Minutes, i.Done, i.Succeeded)).ToList(),
                week.Count(i => i.Done), week.Count(i => i.Succeeded), plan.LastWeek);
        }
        return plans.Values.ToList();
    }

    /// <summary>The tests he noted, and the classes of his timetable named « Contrôle… ».</summary>
    private async Task<IReadOnlyList<ChildTestDto>> TestsAsync(Guid childId, DateOnly today, CancellationToken ct)
    {
        var noted = (await tests.ListAsync(childId, today, ct)).Select(t => new ChildTestDto(t.Date, t.Subject, t.Topic));
        var inTimetable = ScheduleRules.Tests(await schedule.ListAsync(childId, today, ct), today)
            .Select(e => new ChildTestDto(e.Date!.Value, e.Subject ?? "", e.Title));
        return noted.Concat(inTimetable).OrderBy(t => t.Date).ToList();
    }

    /// <summary>
    /// What he had trouble with lately (« Revoir » on his home page), then what an older gap holds back, then the
    /// notions of his class that are still fragile.
    /// </summary>
    private async Task<IReadOnlyList<ChildBlockDto>> BlocksAsync(Guid childId, Domain.Entities.LearnerProfile? profile, DateTime now, CancellationToken ct)
    {
        var byId = GapFinder.Index(await notions.GetReferentialAsync(ct));
        var mastery = (await notions.GetAllMasteriesAsync(childId, ct)).ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var gaps = await mediator.Send(new GetKnowledgeGapsQuery(childId), ct);
        var origin = gaps.SelectMany(g => g.Blocks.Select(b => (b.NotionId, From: $"{g.Root.Level} · {g.Root.Title}")))
            .GroupBy(x => x.NotionId).ToDictionary(g => g.Key, g => g.First().From);

        var recent = (await exercises.ListRecentDifficultiesAsync(childId, 20, ct))
            .Where(a => a.ErrorKind == AttemptErrorKind.Method && a.DifficultyNotionId is { } id && byId.ContainsKey(id)
                        && a.CreatedAt >= now.AddDays(-GetHomeQueryHandler.DifficultyDays)
                        && (!mastery.TryGetValue(id, out var s) || s < CourseRecommender.Mastered))
            .GroupBy(a => a.DifficultyNotionId!.Value)
            .Select(g => (Id: g.Key, Since: (DateTime?)g.Max(a => a.CreatedAt)))
            .OrderByDescending(x => x.Since);
        var scope = StudentScope.From(profile);
        var fragile = mastery
            .Where(m => m.Value < CourseRecommender.Fragile && byId.TryGetValue(m.Key, out var n) && scope.Includes(n.Chapter))
            .OrderBy(m => m.Value)
            .Select(m => (Id: m.Key, Since: (DateTime?)null));
        return recent
            .Concat(gaps.SelectMany(g => g.Blocks).Select(b => (Id: b.NotionId, Since: (DateTime?)null)))
            .Concat(fragile)
            .DistinctBy(x => x.Id)
            .Take(MaxBlocks)
            .Select(x => new ChildBlockDto(x.Id, byId[x.Id].Title, byId[x.Id].Chapter.Subject.Name, x.Since, origin.GetValueOrDefault(x.Id)))
            .ToList();
    }
}

/// <summary>The child's « Programme », to read: without the course material he filed.</summary>
public sealed record GetChildProgrammeQuery(Guid ParentId, Guid ChildId) : IRequest<ProgrammeDto?>;

public class GetChildProgrammeQueryHandler(IParentLinkRepository links, ISender mediator) : IRequestHandler<GetChildProgrammeQuery, ProgrammeDto?>
{
    public async Task<ProgrammeDto?> Handle(GetChildProgrammeQuery request, CancellationToken ct)
    {
        if (!await links.IsLinkedAsync(request.ParentId, request.ChildId, ct))
            return null;
        using var everySubject = SubjectFocus.Use(null);
        var programme = await mediator.Send(new GetProgrammeQuery(request.ChildId), ct);
        return programme with
        {
            Subjects = programme.Subjects
                .Select(s => s with { Chapters = s.Chapters.Select(c => c with { Documents = null }).ToList() }).ToList(),
        };
    }
}

/// <param name="Summary">The tutor's summary; null until he made one. Never an extract of the conversation.</param>
public sealed record ChildSessionDto(
    Guid Id, string Title, string? Chapter, DateTime StartedAt, int Minutes, string? Summary, int Exercises, int Succeeded);

public sealed record ListChildSessionsQuery(Guid ParentId, Guid ChildId) : IRequest<IReadOnlyList<ChildSessionDto>?>;

public class ListChildSessionsQueryHandler(IParentLinkRepository links, ISender mediator)
    : IRequestHandler<ListChildSessionsQuery, IReadOnlyList<ChildSessionDto>?>
{
    public const int Count = 30;

    public async Task<IReadOnlyList<ChildSessionDto>?> Handle(ListChildSessionsQuery request, CancellationToken ct)
    {
        if (!await links.IsLinkedAsync(request.ParentId, request.ChildId, ct))
            return null;
        using var everySubject = SubjectFocus.Use(null);
        return (await mediator.Send(new ListSessionsQuery(request.ChildId, Count), ct))
            // Without a summary, SessionDto.Summary is the tutor's last question: part of the conversation, left out.
            .Select(s => new ChildSessionDto(
                s.ConversationId, s.Title, s.Chapter, s.StartedAt, s.Minutes, s.Summarized ? s.Summary : null, s.Exercises, s.Succeeded))
            .ToList();
    }
}
