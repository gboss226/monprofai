using System.Globalization;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.KnowledgeGraph;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.StudyPlans;

/// <summary>What the diagnostic says about a notion: answered right, wrong, or "je ne sais pas".</summary>
public enum DiagnosticOutcome { Right, Wrong, DontKnow }

/// <summary>How one diagnostic answer moves the mastery of its notion. Pure and tested.</summary>
public static class DiagnosticRule
{
    public const double RightFirst = 0.55;
    public const double WrongFirst = 0.25;
    public const double DontKnowFirst = 0.1;

    /// <param name="previous">The mastery before the diagnostic; null when the notion was never worked on.</param>
    public static double Apply(double? previous, DiagnosticOutcome outcome)
    {
        if (previous is not { } p)
            return outcome switch { DiagnosticOutcome.Right => RightFirst, DiagnosticOutcome.Wrong => WrongFirst, _ => DontKnowFirst };
        // One question says less than the exercises already done: it only nudges the score.
        return outcome switch
        {
            DiagnosticOutcome.Right => Math.Max(p, (p + 0.6) / 2),
            DiagnosticOutcome.Wrong => p * 0.8,
            _ => p * 0.7,
        };
    }
}

/// <summary>Where a chapter stands in class, from the chapters the student ticked as seen.</summary>
public enum ChapterStatus
{
    /// <summary>He ticked no chapter in this subject: every chapter counts.</summary>
    Unknown,
    /// <summary>Done in class.</summary>
    Seen,
    /// <summary>Not done in class yet (he ticked others in this subject).</summary>
    NotYet,
}

/// <summary>Where his class is in the programme. Pure and tested.</summary>
public static class ClassProgress
{
    /// <summary>
    /// The status of every chapter: those in <paramref name="seenChapterIds"/> are seen; in a subject (and class) where
    /// some are seen, the others are not yet; in a subject with none ticked, every chapter is unknown.
    /// </summary>
    public static IReadOnlyDictionary<Guid, ChapterStatus> Of(IEnumerable<Chapter> chapters, IReadOnlyCollection<Guid> seenChapterIds)
    {
        var result = new Dictionary<Guid, ChapterStatus>();
        foreach (var group in chapters.DistinctBy(c => c.Id).GroupBy(c => (c.SubjectId, c.SchoolLevel)))
        {
            var anySeen = group.Any(c => seenChapterIds.Contains(c.Id));
            foreach (var chapter in group)
                result[chapter.Id] = !anySeen ? ChapterStatus.Unknown : seenChapterIds.Contains(chapter.Id) ? ChapterStatus.Seen : ChapterStatus.NotYet;
        }
        return result;
    }

    public static ChapterStatus StatusOf(IReadOnlyDictionary<Guid, ChapterStatus>? progress, Guid chapterId) =>
        progress is not null && progress.TryGetValue(chapterId, out var status) ? status : ChapterStatus.Unknown;
}

/// <summary>A session of the plan before it is saved.</summary>
public sealed record PlannedSession(int Week, int Order, Notion Notion, string Reason, double? MasteryAtStart);

/// <summary>
/// Builds a study plan from the student's mastery and the chapters his class has seen. Pure and tested. Only the
/// chapters seen in class (all of them when he ticked none): fragile notions first (two sessions), then those he is
/// learning, then the ones never worked on, each group in programme order. A prerequisite he does not master comes just
/// before the notion that needs it. The plan is made again each week, so it never runs late: what was not done comes
/// back in the new one, and a chapter newly ticked joins it.
/// </summary>
public static class StudyPlanBuilder
{
    public const int MaxWeeks = 6;

    public static IReadOnlyList<PlannedSession> Build(
        IReadOnlyList<Notion> notionsOfLevel,
        IReadOnlyList<Notion> allNotions,
        IReadOnlyDictionary<Guid, double> mastery,
        int sessionsPerWeek,
        int maxWeeks = MaxWeeks,
        IReadOnlyDictionary<Guid, ChapterStatus>? progress = null,
        IReadOnlyList<Guid>? notionOrder = null)
    {
        double? Score(Notion n) => mastery.TryGetValue(n.Id, out var s) ? s : null;
        bool Mastered(Notion n) => Score(n) is >= CourseRecommender.Mastered;
        bool Seen(Notion n) => ClassProgress.StatusOf(progress, n.Chapter.Id) != ChapterStatus.NotYet;
        var byId = allNotions.ToDictionary(n => n.Id);
        var ordered = notionsOfLevel.Where(Seen).OrderBy(n => n.Chapter.Order).ThenBy(n => n.Order).ToList();
        var seenTicked = progress?.Values.Any(v => v == ChapterStatus.Seen) == true;

        // Fragile first, then being learnt, then never worked on.
        int Need(Notion n) => Score(n) switch { < CourseRecommender.Fragile => 0, null => 2, _ => 1 };
        // The notions he moved first, in his order; then the others by need, in programme order.
        var rank = (notionOrder ?? Array.Empty<Guid>()).Select((id, i) => (id, i)).DistinctBy(x => x.id).ToDictionary(x => x.id, x => x.i);
        int Rank(Notion n) => rank.TryGetValue(n.Id, out var i) ? i : int.MaxValue;
        var priority = ordered.OrderBy(Rank).ThenBy(Need).ThenBy(n => n.Chapter.Order).ThenBy(n => n.Order).ToList();

        var sessions = new List<(Notion Notion, string Reason)>();
        var planned = new HashSet<Guid>();
        var capacity = Math.Max(1, sessionsPerWeek) * maxWeeks;

        void Plan(Notion notion, string? forTitle, int depth)
        {
            if (planned.Contains(notion.Id) || Mastered(notion) || sessions.Count >= capacity)
                return;
            // First the gap the trouble comes from, however far back; then its unmastered prerequisites (one level up is
            // enough to keep the plan short). One of an earlier class never worked on is left out: nothing says he lacks it.
            if (depth == 0)
            {
                if (Score(notion) is not null && GapFinder.Find(notion, byId, mastery) is { } gap && Seen(gap.Root))
                    Plan(gap.Root, notion.Title, depth + 1);
                foreach (var p in notion.Prerequisites)
                {
                    if (byId.TryGetValue(p.PrerequisiteNotionId, out var pre) && Seen(pre)
                        && (Score(pre) is not null || pre.Chapter.SchoolLevel >= notion.Chapter.SchoolLevel))
                        Plan(pre, notion.Title, depth + 1);
                }
            }
            if (sessions.Count >= capacity)
                return;
            planned.Add(notion.Id);
            var score = Score(notion);
            var reason = forTitle is not null
                ? $"Prérequis de « {forTitle} » : il faut le maîtriser avant."
                : score switch
                {
                    null when seenTicked => "Vue en classe, jamais travaillée : on vérifie que c’est acquis.",
                    null => "Nouvelle notion du programme.",
                    < CourseRecommender.Fragile => $"Fragile ({Percent(score.Value)}) : on la reprend.",
                    _ => $"En cours ({Percent(score.Value)}) : on la consolide.",
                };
            sessions.Add((notion, reason));
            if (score is < CourseRecommender.Fragile && sessions.Count < capacity)
                sessions.Add((notion, "Deuxième séance : exercices pour la consolider."));
        }

        foreach (var notion in priority)
            Plan(notion, null, 0);

        return sessions
            .Select((s, i) => new PlannedSession(i / Math.Max(1, sessionsPerWeek) + 1, i + 1, s.Notion, s.Reason, Score(s.Notion)))
            .ToList();
    }

    /// <summary>
    /// Whether a session <b>succeeded</b>: the notion is mastered, or its mastery grew enough since the plan was made. With
    /// n sessions on a notion, the k-th one needs 70 % × k/n of the way from the starting score to mastery.
    /// </summary>
    public static bool IsDone(double? atStart, double? now, int index, int count)
    {
        if (now is not { } current)
            return false;
        if (current >= CourseRecommender.Mastered)
            return true;
        var start = atStart ?? 0;
        var target = start + (CourseRecommender.Mastered - start) * 0.7 * index / Math.Max(1, count);
        return current >= target - 1e-9 && current > start;
    }

    private static string Percent(double score) => score.ToString("P0", CultureInfo.GetCultureInfo("fr-FR"));
}

/// <summary>The week of a plan, and whether a session was followed. Pure and tested.</summary>
public static class PlanWeek
{
    /// <summary>A course counts as a session followed from this many messages (the student's and Paul's).</summary>
    public const int MinMessages = 6;

    /// <summary>Monday 00:00 of the week of <paramref name="utc"/> (UTC).</summary>
    public static DateTime MondayOf(DateTime utc)
    {
        var day = utc.Date;
        return day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
    }

    /// <summary>A plan is made again when its week is over: the first time it is read in a new week.</summary>
    public static bool IsStale(DateTime planCreatedAt, DateTime nowUtc) => MondayOf(planCreatedAt) < MondayOf(nowUtc);

    /// <summary>
    /// How many sessions were followed on each notion since <paramref name="sinceUtc"/>: his guided courses on it with
    /// enough messages. The k-th session of the plan on a notion is followed when there are at least k of them.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> FollowedCourses(IEnumerable<ConversationSummary> courses, DateTime sinceUtc) =>
        courses
            .Where(c => c.Mode == ConversationMode.Course && c.NotionId is not null && c.MessageCount >= MinMessages && c.UpdatedAt >= sinceUtc)
            .GroupBy(c => c.NotionId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
}
