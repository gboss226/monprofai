using System.Globalization;
using System.Text;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>
/// Finds the notions matching what the student says he wants to work on ("les dérivées", "pythagore", "les
/// complexes"), so that the tutor can pick the right one. Accents and case are ignored; words match by their start
/// ("dérivées" finds "Dérivation"); notions of the student's class come first.
/// </summary>
public static class NotionSearch
{
    private static readonly HashSet<string> StopWords =
    [
        "les", "des", "une", "un", "le", "la", "de", "du", "et", "en", "sur", "avec", "pour", "dans", "aux", "au",
        "je", "veux", "voudrais", "travailler", "revoir", "faire", "cours", "chapitre", "notion", "aujourd", "hui",
        "mes", "moi", "qui", "que", "quoi", "est", "sont", "plus", "bien", "comprendre", "apprendre", "exercices",
    ];

    /// <param name="notions">Notions with their chapter loaded.</param>
    public static IReadOnlyList<Notion> Find(string query, IEnumerable<Notion> notions, SchoolLevel? level, int count = 8)
    {
        var words = Words(query).Where(w => w.Length >= 3 && !StopWords.Contains(w)).Distinct().ToList();
        if (words.Count == 0)
            return [];

        return notions
            .Select(n => (Notion: n, Score: Score(words, n)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => level is { } l && x.Notion.Chapter.SchoolLevel == l ? 0 : 1)
            .ThenBy(x => x.Notion.Chapter.SchoolLevel)
            .ThenBy(x => x.Notion.Chapter.Order)
            .ThenBy(x => x.Notion.Order)
            .Take(count)
            .Select(x => x.Notion)
            .ToList();
    }

    private static int Score(List<string> words, Notion notion)
    {
        var title = Words(notion.Title).ToList();
        var context = Words($"{notion.Chapter.Title} {notion.ShortDescription}").ToList();
        var score = 0;
        foreach (var word in words)
        {
            if (title.Any(t => Matches(t, word)))
                score += 3;
            else if (context.Any(t => Matches(t, word)))
                score += 1;
        }
        return score;
    }

    /// <summary>Same word, or same start of at least 5 letters ("derivees" / "derivation", "complexes" / "complexe").</summary>
    private static bool Matches(string candidate, string word)
    {
        if (candidate == word)
            return true;
        var common = 0;
        while (common < candidate.Length && common < word.Length && candidate[common] == word[common])
            common++;
        return common >= Math.Min(5, Math.Min(candidate.Length, word.Length)) && common >= 4;
    }

    private static IEnumerable<string> Words(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            yield break;
        var plain = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            plain.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        foreach (var word in plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            yield return word;
    }
}
