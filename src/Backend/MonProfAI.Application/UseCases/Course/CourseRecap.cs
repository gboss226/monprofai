using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>The end-of-session screen: what was worked on, how mastery moved, what to review and when.</summary>
/// <param name="Summary">The tutor's summary (enregistrer_bilan), without its "À revoir" part.</param>
/// <param name="ToReview">What the tutor asked to review, then the notions where the student made method errors.</param>
/// <param name="NextReviewAt">When to come back: the first flashcard due on these notions, or sooner if a notion is fragile.</param>
public sealed record CourseRecapDto(
    string? Summary,
    IReadOnlyList<string> ToReview,
    IReadOnlyList<RecapNotionDto> Notions,
    DateTime? NextReviewAt,
    Guid? NextReviewNotionId,
    string? NextReviewNotionTitle);

/// <param name="MasteryBefore">Mastery before the first exercise of the session on this notion (null if never worked).</param>
/// <param name="MasteryAfter">Mastery after the last one.</param>
public sealed record RecapNotionDto(Guid NotionId, string Title, double? MasteryBefore, double? MasteryAfter, int Exercises, int Succeeded);

public static class CourseRecap
{
    public const string ReviewMarker = "À revoir :";

    /// <summary>Splits a saved summary into its text and its "À revoir" part.</summary>
    public static (string? Summary, string? Review) SplitSummary(string? saved)
    {
        if (string.IsNullOrWhiteSpace(saved))
            return (null, null);
        var at = saved.IndexOf(ReviewMarker, StringComparison.Ordinal);
        if (at < 0)
            return (saved.Trim(), null);
        var summary = saved[..at].Trim();
        var review = saved[(at + ReviewMarker.Length)..].Trim();
        return (summary.Length > 0 ? summary : null, review.Length > 0 ? review : null);
    }

    /// <summary>
    /// The notions of the session, in the order they were worked on: mastery before the first result and after the
    /// last. A notion without any result keeps its current mastery on both sides.
    /// </summary>
    public static IReadOnlyList<RecapNotionDto> Notions(
        IReadOnlyList<Exercise> exercises, Guid? courseNotionId, string? courseNotionTitle,
        IReadOnlyDictionary<Guid, NotionMastery> current)
    {
        var notions = exercises
            .GroupBy(e => e.NotionId)
            .Select(g =>
            {
                var results = g.Where(e => e.Result is not null).Select(e => e.Result!).OrderBy(r => r.CompletedAt).ToList();
                double? now = current.TryGetValue(g.Key, out var m) ? m.MasteryScore : null;
                return new RecapNotionDto(
                    g.Key,
                    g.First().Notion?.Title ?? courseNotionTitle ?? "Notion",
                    results.Count > 0 ? results[0].MasteryBefore : now,
                    results.Count > 0 ? results[^1].MasteryAfter : now,
                    g.Count(),
                    results.Count(r => r.Succeeded));
            })
            .ToList();

        if (courseNotionId is { } id && notions.All(n => n.NotionId != id))
        {
            double? now = current.TryGetValue(id, out var m) ? m.MasteryScore : null;
            notions.Insert(0, new RecapNotionDto(id, courseNotionTitle ?? "Notion", now, now, 0, 0));
        }
        return notions;
    }

    /// <summary>Days before reviewing a notion, from its mastery: soon when fragile, later when mastered.</summary>
    public static int DaysBeforeReview(double? mastery) => mastery switch
    {
        null or < 0.4 => 1,
        < 0.75 => 3,
        _ => 7,
    };

    /// <summary>
    /// The next review: for each notion, the sooner of its first flashcard due and the date its mastery calls for;
    /// then the soonest notion. Never in the past.
    /// </summary>
    public static (DateTime At, RecapNotionDto Notion)? NextReview(
        IReadOnlyList<RecapNotionDto> notions, IReadOnlyList<Flashcard> flashcards, DateTime now)
    {
        (DateTime At, RecapNotionDto Notion)? next = null;
        foreach (var notion in notions)
        {
            var at = now.Date.AddDays(DaysBeforeReview(notion.MasteryAfter));
            var due = flashcards.Where(c => c.NotionId == notion.NotionId).Select(c => (DateTime?)c.DueAt).Min();
            if (due is { } d && d < at)
                at = d < now ? now : d;
            if (next is null || at < next.Value.At)
                next = (at, notion);
        }
        return next;
    }

    public static CourseRecapDto Build(
        string? savedSummary, IReadOnlyList<Exercise> exercises, Guid? courseNotionId, string? courseNotionTitle,
        IReadOnlyDictionary<Guid, NotionMastery> current, IReadOnlyList<Flashcard> flashcards, DateTime now)
    {
        var (summary, review) = SplitSummary(savedSummary);
        var notions = Notions(exercises, courseNotionId, courseNotionTitle, current);

        var toReview = new List<string>();
        if (review is not null)
            toReview.Add(review);
        foreach (var title in exercises
                     .SelectMany(e => e.Attempts)
                     .Where(a => a.ErrorKind == AttemptErrorKind.Method && a.DifficultyNotion is not null)
                     .Select(a => a.DifficultyNotion!.Title)
                     .Distinct())
        {
            if (review is null || !review.Contains(title, StringComparison.OrdinalIgnoreCase))
                toReview.Add($"Méthode : {title}");
        }

        var next = NextReview(notions, flashcards, now);
        return new CourseRecapDto(summary, toReview, notions, next?.At, next?.Notion.NotionId, next?.Notion.Title);
    }
}
