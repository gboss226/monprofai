using System.Globalization;
using MonProfAI.Application.UseCases.Course;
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

/// <summary>A session of the plan before it is saved.</summary>
public sealed record PlannedSession(int Week, int Order, Notion Notion, string Reason, double? MasteryAtStart);

/// <summary>
/// Builds a study plan from the student's mastery. Pure and tested. Notions of his class that are not mastered, by
/// priority: fragile ones (two sessions), those he is learning, then new ones, each group in programme order; a
/// prerequisite he does not master comes just before the notion that needs it. At most <c>maxWeeks</c> weeks.
/// </summary>
public static class StudyPlanBuilder
{
    public const int MaxWeeks = 6;

    public static IReadOnlyList<PlannedSession> Build(
        IReadOnlyList<Notion> notionsOfLevel,
        IReadOnlyList<Notion> allNotions,
        IReadOnlyDictionary<Guid, double> mastery,
        int sessionsPerWeek,
        int maxWeeks = MaxWeeks)
    {
        double? Score(Notion n) => mastery.TryGetValue(n.Id, out var s) ? s : null;
        bool Mastered(Notion n) => Score(n) is >= CourseRecommender.Mastered;
        var byId = allNotions.ToDictionary(n => n.Id);
        var ordered = notionsOfLevel.OrderBy(n => n.Chapter.Order).ThenBy(n => n.Order).ToList();

        var priority = ordered.Where(n => Score(n) is < CourseRecommender.Fragile)
            .Concat(ordered.Where(n => Score(n) is >= CourseRecommender.Fragile and < CourseRecommender.Mastered))
            .Concat(ordered.Where(n => Score(n) is null))
            .ToList();

        var sessions = new List<(Notion Notion, string Reason)>();
        var planned = new HashSet<Guid>();
        var capacity = sessionsPerWeek * maxWeeks;

        void Plan(Notion notion, string? forTitle, int depth)
        {
            if (planned.Contains(notion.Id) || Mastered(notion) || sessions.Count >= capacity)
                return;
            // Its unmastered prerequisites first (one level up is enough to keep the plan short).
            if (depth == 0)
            {
                foreach (var p in notion.Prerequisites)
                {
                    if (byId.TryGetValue(p.PrerequisiteNotionId, out var pre))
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
    /// Whether a session is done: the notion is mastered, or its mastery grew enough since the plan was made. With n
    /// sessions on a notion, the k-th one needs 70 % × k/n of the way from the starting score to mastery.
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
