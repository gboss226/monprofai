using MonProfAI.Application.UseCases.CoursePlans;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>What is searched in one past session: its name, its notion and chapter, the tutor's summary, its exercises.</summary>
public sealed record SessionText(Guid Id, DateTime Date, string Name, string? Notion, string? Chapter, string? Summary, IReadOnlyList<string> Exercises);

/// <summary>
/// Finds the student's past sessions about something (« fractions », « Pythagore », « la Révolution »): every word of
/// three letters or more counts, without accents or plural. Pure and tested; the tutor's <c>chercher_seances</c> tool uses it.
/// </summary>
public static class SessionSearch
{
    public const int MaxResults = 4;

    private static readonly HashSet<string> StopWords =
    [
        "les", "des", "une", "sur", "avec", "pour", "dans", "par", "que", "qui", "est", "son", "ses", "aux", "du", "de", "la", "le",
        "seance", "seances", "cours", "fois", "derniere", "dernier", "avant", "deja", "vu", "vue",
    ];

    public static IReadOnlyList<SessionText> Find(string query, IEnumerable<SessionText> sessions, int max = MaxResults)
    {
        var words = Words(query);
        if (words.Count == 0)
            return [];
        return sessions
            .Select(s => (Session: s, Score: Score(words, Haystack(s))))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score).ThenByDescending(x => x.Session.Date)
            .Take(max)
            .Select(x => x.Session)
            .ToList();
    }

    private static int Score(IReadOnlyList<string> words, string haystack) => words.Count(haystack.Contains);

    private static string Haystack(SessionText s) => " " + IntentDetector.Normalize(string.Join(" ",
        new[] { s.Name, s.Notion, s.Chapter, s.Summary }.Concat(s.Exercises).Where(t => !string.IsNullOrWhiteSpace(t)))) + " ";

    /// <summary>The words that count, normalised, without a final s or x (« fractions » finds « fraction »).</summary>
    public static IReadOnlyList<string> Words(string text) =>
        IntentDetector.Normalize(text)
            .Split([' ', '\'', ',', '.', '!', '?', ';', ':', '-', '(', ')', '«', '»', '"'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 3 && !StopWords.Contains(w))
            .Select(w => w.Length > 4 && (w.EndsWith('s') || w.EndsWith('x')) ? w[..^1] : w)
            .Distinct()
            .ToList();
}
