using MonProfAI.Application.UseCases.Course;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.KnowledgeGraph;

/// <summary>A notion the student is stuck on, and the older one that holds him back.</summary>
/// <param name="Root">The gap: a fragile notion with no fragile notion under it.</param>
/// <param name="Path">From the gap to the blocked notion, both included, following the prerequisites.</param>
public sealed record KnowledgeGap(Notion Blocked, Notion Root, double Mastery, IReadOnlyList<Notion> Path);

/// <summary>
/// Goes up the prerequisite graph from a notion the student is stuck on, to the gap the trouble comes from: a 2nde
/// student stuck on functions may lack the calcul littéral of 3ème. Pure and tested.
/// <para>
/// A mastered prerequisite closes its branch (what is under it holds). An unknown one, never worked on, is gone
/// through but never named as the gap: only what he showed he does not master is.
/// </para>
/// </summary>
public static class GapFinder
{
    public static KnowledgeGap? Find(Notion blocked, IReadOnlyDictionary<Guid, Notion> byId, IReadOnlyDictionary<Guid, double> mastery)
    {
        // Breadth first: the path kept to each prerequisite is the shortest one.
        var parent = new Dictionary<Guid, Notion>();
        var found = new List<Notion>();
        var queue = new Queue<Notion>();
        queue.Enqueue(blocked);
        while (queue.TryDequeue(out var notion))
        {
            foreach (var prerequisite in NotMastered(notion, byId, mastery))
            {
                if (prerequisite.Id == blocked.Id || !parent.TryAdd(prerequisite.Id, notion))
                    continue;
                found.Add(prerequisite);
                queue.Enqueue(prerequisite);
            }
        }

        // A fragile notion with another one under it is not the origin; then the earliest class, then the weakest.
        var root = found
            .Where(n => IsFragile(n, mastery))
            .OrderBy(n => HasFragileUnder(n, byId, mastery))
            .ThenBy(n => n.Chapter.SchoolLevel)
            .ThenBy(n => mastery[n.Id])
            .FirstOrDefault();
        if (root is null)
            return null;

        var path = new List<Notion> { root };
        while (path[^1].Id != blocked.Id)
            path.Add(parent[path[^1].Id]);
        return new KnowledgeGap(blocked, root, mastery[root.Id], path);
    }

    /// <summary>The direct prerequisites he does not master, or that nothing is known about.</summary>
    public static IEnumerable<Notion> NotMastered(
        Notion notion, IReadOnlyDictionary<Guid, Notion> byId, IReadOnlyDictionary<Guid, double> mastery) =>
        notion.Prerequisites
            .Select(p => byId.GetValueOrDefault(p.PrerequisiteNotionId))
            .OfType<Notion>()
            .Where(n => !(mastery.TryGetValue(n.Id, out var score) && score >= CourseRecommender.Mastered));

    private static bool IsFragile(Notion notion, IReadOnlyDictionary<Guid, double> mastery) =>
        mastery.TryGetValue(notion.Id, out var score) && score < CourseRecommender.Fragile;

    private static bool HasFragileUnder(
        Notion notion, IReadOnlyDictionary<Guid, Notion> byId, IReadOnlyDictionary<Guid, double> mastery)
    {
        var seen = new HashSet<Guid> { notion.Id };
        var stack = new Stack<Notion>();
        stack.Push(notion);
        while (stack.TryPop(out var current))
            foreach (var prerequisite in NotMastered(current, byId, mastery))
                if (seen.Add(prerequisite.Id))
                {
                    if (IsFragile(prerequisite, mastery))
                        return true;
                    stack.Push(prerequisite);
                }
        return false;
    }

    /// <summary>Every notion of the referential by id, each with its chapter and subject set.</summary>
    public static IReadOnlyDictionary<Guid, Notion> Index(IEnumerable<Subject> referential)
    {
        var byId = new Dictionary<Guid, Notion>();
        foreach (var subject in referential)
            foreach (var chapter in subject.Chapters)
            {
                chapter.Subject = subject;
                foreach (var notion in chapter.Notions)
                {
                    notion.Chapter = chapter;
                    byId[notion.Id] = notion;
                }
            }
        return byId;
    }
}
