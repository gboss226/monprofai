using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.LevelChecks;

/// <summary>What the diagnostic says about a notion.</summary>
public static class NotionLevels
{
    public const string Mastered = "acquis";
    public const string Fragile = "fragile";
    public const string ToReview = "a_revoir";

    /// <summary>For comparisons: higher is better.</summary>
    public static int Rank(string level) => level switch { Mastered => 2, Fragile => 1, _ => 0 };
}

/// <summary>The kinds of mistake the diagnostic tells apart.</summary>
public static class ErrorTypes
{
    public const string Notion = "notion";
    public const string Method = "methode";
    public const string Calculation = "calcul";
    public const string Slip = "etourderie";

    public static readonly IReadOnlyList<string> All = [Notion, Method, Calculation, Slip];

    public static string? Normalize(string? value)
    {
        var v = value?.Trim().ToLowerInvariant().Replace("é", "e").Replace("è", "e");
        return v switch
        {
            null or "" => null,
            "notion" or "comprehension" or "cours" => Notion,
            "methode" or "method" => Method,
            "calcul" or "calculation" => Calculation,
            "etourderie" or "inattention" => Slip,
            _ => Notion,
        };
    }
}

/// <summary>
/// The adaptive diagnostic. Pure and tested. Each notion gets a medium question first; then, once every notion has
/// one, a harder question if he got it right, an easier one if not. Two right: mastered; one: fragile; none: to review.
/// </summary>
public static class LevelCheckRules
{
    public const int MaxNotions = 5;
    public const int QuestionsPerNotion = 2;
    public const int FirstDifficulty = 2;

    /// <summary>The question to ask next (not asked yet), or null when the diagnostic is over.</summary>
    public static LevelCheckQuestion? Next(IReadOnlyCollection<LevelCheckQuestion> questions)
    {
        var notions = questions.GroupBy(q => q.NotionId).OrderBy(g => g.First().NotionOrder).ToList();

        // First round: a medium question on each notion.
        foreach (var notion in notions)
            if (!notion.Any(q => q.AskedOrder is not null))
                return Closest(notion, FirstDifficulty);

        // Second round: harder after a right answer, easier after a wrong one or « je ne sais pas ».
        foreach (var notion in notions)
        {
            var asked = notion.Where(q => q.AskedOrder is not null).ToList();
            if (asked.Count != 1 || asked[0].Correct is not { } right)
                continue;
            var wanted = right ? asked[0].Difficulty + 1 : asked[0].Difficulty - 1;
            var next = notion.Where(q => q.AskedOrder is null && (right ? q.Difficulty > asked[0].Difficulty : q.Difficulty < asked[0].Difficulty))
                .OrderBy(q => Math.Abs(q.Difficulty - wanted))
                .FirstOrDefault();
            if (next is not null)
                return next;
        }
        return null;
    }

    private static LevelCheckQuestion? Closest(IEnumerable<LevelCheckQuestion> notion, int difficulty) =>
        notion.OrderBy(q => Math.Abs(q.Difficulty - difficulty)).ThenByDescending(q => q.Difficulty).FirstOrDefault();

    /// <summary>The level of a notion from the questions answered on it.</summary>
    public static string Level(IEnumerable<LevelCheckQuestion> ofNotion)
    {
        var answered = ofNotion.Where(q => q.Correct is not null).ToList();
        var right = answered.Count(q => q.Correct == true);
        if (answered.Count <= 1)
            return right == 1 ? NotionLevels.Mastered : NotionLevels.ToReview;
        return right == answered.Count ? NotionLevels.Mastered : right > 0 ? NotionLevels.Fragile : NotionLevels.ToReview;
    }

    /// <summary>How many questions he will have, announced at the start.</summary>
    public static int Total(IReadOnlyCollection<LevelCheckQuestion> questions) =>
        questions.Select(q => q.NotionId).Distinct().Count() * QuestionsPerNotion;

    /// <summary>The mastery a notion gets from its level; <paramref name="previous"/> is null when never worked on.</summary>
    public static double Mastery(double? previous, string level) => level switch
    {
        NotionLevels.Mastered => Math.Max(previous ?? 0, 0.8),
        NotionLevels.Fragile => previous is { } p ? Math.Clamp((p + 0.45) / 2, 0.3, 0.6) : 0.45,
        _ => previous is { } q ? Math.Min(q, 0.3) : 0.15,
    };
}
