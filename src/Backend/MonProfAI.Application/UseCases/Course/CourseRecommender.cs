using MonProfAI.Application.UseCases.KnowledgeGraph;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>A notion proposed to the student, with the reason shown to him and to the tutor.</summary>
public sealed record NotionSuggestion(Notion Notion, double? Mastery, string Reason);

/// <summary>
/// Picks what a student should work on next, from his class, his mastery and the prerequisite graph. Pure and tested,
/// so that it can be tuned on its own. In order:
/// <list type="number">
///   <item>the gap behind a notion of his class he does not master: the fragile prerequisite (score &lt; 0.4) the trouble
///   comes from, however far back in the graph (see <see cref="GapFinder"/>);</item>
///   <item>a notion of his class he is learning (0.4 to 0.75): consolidate it;</item>
///   <item>a fragile notion of his class: go back over it;</item>
///   <item>a new notion of his class whose prerequisites are mastered (or that has none), in programme order. A
///   prerequisite of an earlier class never worked on here does not hold it back: nothing says he lacks it.</item>
/// </list>
/// </summary>
public static class CourseRecommender
{
    public const double Fragile = 0.4;
    public const double Mastered = 0.75;

    /// <param name="level">The student's class; null when unknown (profile not filled in): every class is considered.</param>
    public static IReadOnlyList<NotionSuggestion> Suggest(
        SchoolLevel? level,
        IReadOnlyList<Notion> notions,
        IReadOnlyDictionary<Guid, double> mastery,
        int count = 5)
    {
        double? Score(Notion n) => mastery.TryGetValue(n.Id, out var s) ? s : null;
        var byId = notions.ToDictionary(n => n.Id);
        var ofLevel = notions
            .Where(n => level is null || n.Chapter.SchoolLevel == level)
            .OrderBy(n => n.Chapter.SchoolLevel).ThenBy(n => n.Chapter.Order).ThenBy(n => n.Order)
            .ToList();
        var learning = ofLevel.Where(n => Score(n) is >= Fragile and < Mastered).ToList();

        var suggestions = new List<NotionSuggestion>();
        void Add(Notion notion, string reason)
        {
            if (suggestions.Count < count && suggestions.All(s => s.Notion.Id != notion.Id))
                suggestions.Add(new NotionSuggestion(notion, Score(notion), reason));
        }

        foreach (var notion in learning.Concat(ofLevel.Where(n => Score(n) is < Fragile)))
        {
            if (GapFinder.Find(notion, byId, mastery) is { } gap)
                Add(gap.Root, gap.Root.Chapter.SchoolLevel < notion.Chapter.SchoolLevel
                    ? $"Cette notion de {TutorPromptBuilder.LevelLabel(gap.Root.Chapter.SchoolLevel)} te bloque pour « {notion.Title} »."
                    : $"Ce prérequis te bloque pour « {notion.Title} ».");
        }

        foreach (var notion in learning.OrderBy(n => Score(n)))
            Add(notion, "Tu es en train de l'apprendre : on la consolide.");

        foreach (var notion in ofLevel.Where(n => Score(n) is < Fragile).OrderBy(n => Score(n)))
            Add(notion, "Elle est encore fragile : on la reprend.");

        foreach (var notion in ofLevel.Where(n => Score(n) is null))
        {
            var ready = notion.Prerequisites.All(p =>
                !byId.TryGetValue(p.PrerequisiteNotionId, out var pre) || Score(pre) is >= Mastered
                || (Score(pre) is null && pre.Chapter.SchoolLevel < notion.Chapter.SchoolLevel));
            if (ready)
                Add(notion, notion.Prerequisites.Count == 0
                    ? "Nouvelle notion du programme."
                    : "Nouvelle notion : tu maîtrises ce qu'il faut pour la commencer.");
        }

        return suggestions;
    }
}
