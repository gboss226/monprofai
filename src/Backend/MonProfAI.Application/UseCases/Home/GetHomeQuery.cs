using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Application.UseCases.StudyPlans;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Home;

/// <param name="OffsetMinutes">The browser's time-zone offset (<c>Date.getTimezoneOffset()</c>), for "today" and the week.</param>
public sealed record GetHomeQuery(Guid UserId, int OffsetMinutes) : IRequest<HomeDto>;

/// <summary>Everything the home page shows, in one call.</summary>
public sealed record HomeDto(
    string? Level,
    NextTestDto? NextTest,
    ResumeDto? Resume,
    IReadOnlyList<TodayItemDto> Today,
    WeekDto Week,
    IReadOnlyList<ChapterProgressDto> Programme,
    HomeStudyPlanDto? StudyPlan,
    int FlashcardsDue,
    Guid? FlashcardsNotionId,
    IReadOnlyList<string> MissingSubjects,
    int Streak = 0);

/// <summary>The next test: one he noted in his planning, or the date of a revision plan (then its course).</summary>
public sealed record NextTestDto(DateOnly Date, string Topic, Guid? ConversationId, string? Subject = null);

/// <summary>The latest course, to take it up where it stopped.</summary>
/// <param name="Step">« Exemple guidé, étape 2 sur 4 », from the plan.</param>
/// <param name="Next">The last question Paul asked, or the summary of the course.</param>
/// <param name="Formulas">The last formulas on the board (LaTeX), most recent last.</param>
public sealed record ResumeDto(
    Guid ConversationId, string? Chapter, string Title, DateTime UpdatedAt, string? Step, string? Next, IReadOnlyList<string> Formulas);

/// <param name="Kind">exercice, flashcards, revoir or plan.</param>
/// <param name="Link">Where a click goes, if anywhere (a page of the app).</param>
public sealed record TodayItemDto(string Kind, string Title, string Detail, bool Done, string? Link);

public sealed record WeekDayDto(DateOnly Date, int Minutes, bool IsToday);

public sealed record WeekDto(IReadOnlyList<WeekDayDto> Days, int TotalMinutes, string Total);

/// <param name="Number">Its number in the programme of its subject.</param>
/// <param name="Mastery">Mean mastery of the chapter (0 to 1), null when not started.</param>
/// <param name="Current">The chapter of the course in progress.</param>
public sealed record ChapterProgressDto(int Number, Guid Id, string Title, double? Mastery, bool Current, string Subject);

public sealed record HomeStudyPlanDto(int Done, int Total, string? NextTitle, Guid? NextNotionId, int? NextMinutes, int? NextWeek);

public class GetHomeQueryHandler : IRequestHandler<GetHomeQuery, HomeDto>
{
    public const int MaxToday = 4;
    public const int DifficultyDays = 7;

    private readonly INotionRepository _notions;
    private readonly IExerciseRepository _exercises;
    private readonly IConversationRepository _conversations;
    private readonly ICoursePlanRepository _plans;
    private readonly IFlashcardRepository _flashcards;
    private readonly IStudyPlanRepository _studyPlans;
    private readonly ILearnerProfileRepository _profiles;
    private readonly ISchoolTestRepository? _tests;
    private readonly IScheduleRepository? _schedule;

    public GetHomeQueryHandler(
        INotionRepository notions, IExerciseRepository exercises, IConversationRepository conversations, ICoursePlanRepository plans,
        IFlashcardRepository flashcards, IStudyPlanRepository studyPlans, ILearnerProfileRepository profiles,
        ISchoolTestRepository? tests = null, IScheduleRepository? schedule = null)
    {
        _schedule = schedule;
        _tests = tests;
        _notions = notions;
        _exercises = exercises;
        _conversations = conversations;
        _plans = plans;
        _flashcards = flashcards;
        _studyPlans = studyPlans;
        _profiles = profiles;
    }

    public async Task<HomeDto> Handle(GetHomeQuery request, CancellationToken ct)
    {
        var offset = Math.Clamp(request.OffsetMinutes, -14 * 60, 14 * 60);
        var nowUtc = DateTime.UtcNow;
        var nowLocal = HomeRules.ToLocal(nowUtc, offset);
        var today = DateOnly.FromDateTime(nowLocal);
        bool IsToday(DateTime utc) => DateOnly.FromDateTime(HomeRules.ToLocal(utc, offset)) == today;

        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        var level = profile is { OnboardingCompleted: true } ? profile.SchoolLevel : (SchoolLevel?)null;
        // The programme of his class in his subjects, from the onboarding questionnaire.
        var scope = StudentScope.From(profile);
        var masteries = (await _notions.GetAllMasteriesAsync(request.UserId, ct)).ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var referential = await _notions.GetReferentialAsync(ct);
        int SubjectRank(Subject subject)
        {
            var i = scope.SubjectNames.ToList().FindIndex(name => level is { } l && SchoolSubjects.CodeFor(name, l) == subject.Code);
            return i < 0 ? int.MaxValue : i;
        }
        var chapters = referential
            .SelectMany(s => s.Chapters.Select(c => { c.Subject = s; return c; }))
            .Where(scope.Includes)
            .OrderBy(c => SubjectRank(c.Subject)).ThenBy(c => c.Subject.Code == SchoolSubjects.Maths ? 0 : 1).ThenBy(c => c.Subject.Name)
            .ThenBy(c => c.SchoolLevel).ThenBy(c => c.Order)
            .ToList();
        var notions = referential
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => { n.Chapter = c; c.Subject = s; return n; })))
            .ToDictionary(n => n.Id);
        // In a subject's space: only what belongs to it (the subject a course was started in, else its notion's).
        bool InSubject(string? subjectName, Guid? notionId) =>
            SubjectFocus.Includes(profile, subjectName, notionId is { } id && notions.TryGetValue(id, out var nn) ? nn.Chapter.Subject.Code : null);
        int ChapterNumber(Guid chapterId) =>
            chapters.FirstOrDefault(c => c.Id == chapterId) is { } chapter
                ? chapters.Where(c => c.SubjectId == chapter.SubjectId).ToList().IndexOf(chapter) + 1
                : 0;

        // The next test.
        NextTestDto? test = null;
        if (await _plans.GetNextTestAsync(request.UserId, today, ct) is { DueDate: { } due } revision)
        {
            var topic = revision.Notion?.Chapter?.Title ?? revision.Title.Replace("Réviser · ", "");
            test = new NextTestDto(due, topic.ToLower(System.Globalization.CultureInfo.GetCultureInfo("fr-FR")), revision.ConversationId);
        }
        if (_tests is not null && (await _tests.ListAsync(request.UserId, today, ct)).FirstOrDefault() is { } noted
            && (test is null || noted.Date < test.Date))
            test = new NextTestDto(noted.Date, noted.Topic, null, noted.Subject);
        // A class of the timetable named « Contrôle… » is a test too.
        if (_schedule is not null
            && Planning.ScheduleRules.Tests(await _schedule.ListAsync(request.UserId, today, ct), today).FirstOrDefault() is { } inTimetable
            && (test is null || inTimetable.Date < test.Date))
            test = new NextTestDto(inTimetable.Date!.Value, inTimetable.Title, null, inTimetable.Subject);

        // Where the latest course stopped.
        ResumeDto? resume = null;
        Guid? currentChapter = null;
        if ((await _conversations.ListRecentCoursesAsync(request.UserId, null, 20, ct)).FirstOrDefault(c => InSubject(c.Subject, c.NotionId)) is { } course)
        {
            var plan = await _plans.GetCurrentAsync(course.Id, request.UserId, ct);
            var messages = await _conversations.GetLastMessagesAsync(course.Id, 30, ct);
            var notion = course.NotionId is { } nid && notions.TryGetValue(nid, out var n) ? n : null;
            currentChapter = notion?.ChapterId;
            string? step = null;
            if (plan is not null && CoursePlanRules.Current(plan) is { } current)
            {
                var ordered = CoursePlanRules.Ordered(plan);
                step = $"{current.Title}, étape {ordered.ToList().IndexOf(current) + 1} sur {ordered.Count}.";
            }
            else if (plan is { Status: CoursePlanStatus.Done })
                step = "Plan terminé.";
            var lastTutor = messages.LastOrDefault(m => m.Role == MessageRole.Assistant)?.Content;
            var chapterNumber = notion is null ? 0 : ChapterNumber(notion.ChapterId);
            resume = new ResumeDto(
                course.Id,
                notion is null ? null : chapterNumber > 0 ? $"Ch. {chapterNumber} {notion.Chapter.Title}" : notion.Chapter.Title,
                notion?.Title ?? plan?.Title ?? "Cours particulier",
                course.UpdatedAt,
                step,
                HomeRules.LastQuestion(lastTutor) ?? course.Summary,
                HomeRules.LastFormulas(messages.Select(m => m.Board)));
        }

        // Today: exercises done, flashcards due, a notion to go back to, the next session of the study plan.
        var todo = new List<TodayItemDto>();
        foreach (var result in (await _exercises.GetRecentResultsAsync(request.UserId, 20, ct)).Where(r => IsToday(r.CompletedAt)).Take(2))
        {
            var with = result.Exercise.ConversationId is null ? "fait seul" : "fait avec Paul";
            var hints = result.HintsUsed switch { 0 => "sans indice", 1 => "1 indice", var h => $"{h} indices" };
            todo.Add(new("exercice", HomeRules.ExerciseLabel(result.Exercise.Statement), $"{with}, {hints}", true, null));
        }

        var cards = (await _flashcards.ListAsync(request.UserId, null, ct)).Where(c => InSubject(null, c.NotionId)).ToList();
        var dueCards = cards.Where(c => c.DueAt <= nowUtc).ToList();
        var dueNotion = dueCards.GroupBy(c => c.NotionId).OrderByDescending(g => g.Count()).Select(g => (Guid?)g.Key).FirstOrDefault();
        if (dueCards.Count > 0)
        {
            var titles = dueCards.Select(c => c.NotionId).Distinct().Select(id => notions.TryGetValue(id, out var nn) ? Short(nn.Title) : null)
                .OfType<string>().Take(3);
            todo.Add(new("flashcards", $"{dueCards.Count} flashcard{(dueCards.Count > 1 ? "s" : "")} à revoir",
                $"{string.Join(", ", titles)} · {HomeRules.FlashcardMinutes(dueCards.Count)} min", false, $"/flashcards/{dueNotion}"));
        }
        else if (cards.Count(c => c.LastReviewedAt is { } at && IsToday(at)) is > 0 and var reviewed)
            todo.Add(new("flashcards", "Flashcards révisées", $"{reviewed} carte{(reviewed > 1 ? "s" : "")} aujourd'hui", true, null));

        var difficulty = (await _exercises.ListRecentDifficultiesAsync(request.UserId, 20, ct))
            .Where(a => a.ErrorKind == AttemptErrorKind.Method && a.DifficultyNotionId is { } id && notions.ContainsKey(id) && InSubject(null, id)
                        && a.CreatedAt >= nowUtc.AddDays(-DifficultyDays)
                        && (!masteries.TryGetValue(id, out var s) || s < CourseRecommender.Mastered))
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefault();
        if (difficulty is not null)
        {
            var notion = notions[difficulty.DifficultyNotionId!.Value];
            todo.Add(new("revoir", $"Revoir : {notion.Title}",
                $"tu as eu du mal {HomeRules.DayName(HomeRules.ToLocal(difficulty.CreatedAt, offset), nowLocal)} · 10 min", false, $"/cours/n/{notion.Id}"));
        }

        HomeStudyPlanDto? studyPlan = null;
        // This week's plan (made again if it is from an earlier week), with the sessions he followed.
        if (await StudyPlanWeekly.CurrentAsync(_studyPlans, _notions, _profiles, request.UserId, nowUtc, ct) is { } sp)
        {
            var followed = PlanWeek.FollowedCourses(
                await _conversations.ListForUserAsync(request.UserId, ct), PlanWeek.MondayOf(sp.Plan.CreatedAt));
            var dto = GetStudyPlanQueryHandler.ToDto(sp.Plan, sp.Mastery, followed, sp.Progress);
            var next = dto.Next;
            studyPlan = new HomeStudyPlanDto(dto.Items.Count(i => i.Done), dto.Items.Count, next?.NotionTitle, next?.NotionId, next?.Minutes, next?.Week);
            if (next is not null && difficulty?.DifficultyNotionId != next.NotionId)
                todo.Add(new("plan", $"Séance du plan : {next.NotionTitle}", $"{next.Minutes} min · {next.Reason}", false, $"/cours/n/{next.NotionId}"));
        }

        // The week, Monday to Sunday.
        var monday = HomeRules.WeekStart(today);
        var mondayUtc = DateTime.SpecifyKind(monday.ToDateTime(TimeOnly.MinValue).AddMinutes(offset), DateTimeKind.Utc);
        // One read for the week and the series of days in a row, which goes back further than Monday.
        var sinceUtc = DateTime.SpecifyKind(
            today.AddDays(-HomeRules.StreakLookbackDays).ToDateTime(TimeOnly.MinValue).AddMinutes(offset), DateTimeKind.Utc);
        var times = await _conversations.ListMessageTimesAsync(request.UserId, sinceUtc < mondayUtc ? sinceUtc : mondayUtc, ct);
        var minutes = HomeRules.MinutesPerDay(times, offset, monday);
        var streak = HomeRules.Streak(times, offset, today);
        var week = new WeekDto(
            Enumerable.Range(0, 7).Select(i => new WeekDayDto(monday.AddDays(i), minutes[i], monday.AddDays(i) == today)).ToList(),
            minutes.Sum(),
            HomeRules.Duration(minutes.Sum()));

        var programme = chapters.Select(c => new ChapterProgressDto(
                ChapterNumber(c.Id), c.Id, c.Title, HomeRules.ChapterMastery(c.Notions.Select(n => n.Id), masteries), c.Id == currentChapter,
                c.Subject.Name))
            .ToList();

        return new HomeDto(
            level is { } l ? TutorPromptBuilder.LevelLabel(l) : null,
            test,
            resume,
            todo.Take(MaxToday).ToList(),
            week,
            programme,
            studyPlan,
            dueCards.Count,
            dueNotion ?? cards.Select(c => (Guid?)c.NotionId).FirstOrDefault(),
            scope.SubjectsWithoutProgramme(referential),
            streak);
    }

    /// <summary>« Module et argument d'un nombre complexe » → « module et argument d'un nombre complexe », for a list.</summary>
    private static string Short(string title) => title.Length > 1 ? char.ToLowerInvariant(title[0]) + title[1..] : title;
}
