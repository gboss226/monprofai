using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.KnowledgeGraph;

/// <param name="Level">« 3ème ».</param>
/// <param name="Mastery">0 to 1; null when never worked on.</param>
public sealed record GapNotionDto(Guid NotionId, string Title, string Level, string Subject, double? Mastery);

/// <param name="Root">The gap to fill: the reminder is about it.</param>
/// <param name="Path">From the gap to the first notion it blocks, both included.</param>
/// <param name="Blocks">The notions it blocks.</param>
/// <param name="EarlierClass">The gap dates from an earlier class than what it blocks.</param>
public sealed record KnowledgeGapDto(
    GapNotionDto Root, IReadOnlyList<GapNotionDto> Path, IReadOnlyList<GapNotionDto> Blocks, bool EarlierClass);

/// <summary>
/// The gaps that hold the student back in his class, the one that blocks the most first. With
/// <paramref name="NotionId"/>: the gap behind that notion only, if there is one.
/// </summary>
public sealed record GetKnowledgeGapsQuery(Guid UserId, Guid? NotionId = null) : IRequest<IReadOnlyList<KnowledgeGapDto>>;

public class GetKnowledgeGapsQueryHandler : IRequestHandler<GetKnowledgeGapsQuery, IReadOnlyList<KnowledgeGapDto>>
{
    public const int MaxGaps = 3;

    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;

    public GetKnowledgeGapsQueryHandler(INotionRepository notions, ILearnerProfileRepository profiles)
    {
        _notions = notions;
        _profiles = profiles;
    }

    public async Task<IReadOnlyList<KnowledgeGapDto>> Handle(GetKnowledgeGapsQuery request, CancellationToken ct)
    {
        var byId = GapFinder.Index(await _notions.GetReferentialAsync(ct));
        var mastery = (await _notions.GetAllMasteriesAsync(request.UserId, ct)).ToDictionary(m => m.NotionId, m => m.MasteryScore);

        IEnumerable<Notion> stuck;
        if (request.NotionId is { } id)
            stuck = byId.TryGetValue(id, out var one) ? [one] : [];
        else
        {
            // What he works on in his class and does not master yet. Its gap may come from another subject.
            var scope = StudentScope.From(await _profiles.GetByUserIdAsync(request.UserId));
            stuck = byId.Values.Where(n =>
                scope.Includes(n.Chapter) && mastery.TryGetValue(n.Id, out var s) && s < CourseRecommender.Mastered);
        }

        return Group(stuck.Select(n => GapFinder.Find(n, byId, mastery)).OfType<KnowledgeGap>(), mastery).Take(MaxGaps).ToList();
    }

    /// <summary>One line per gap, with everything it blocks.</summary>
    public static IEnumerable<KnowledgeGapDto> Group(IEnumerable<KnowledgeGap> gaps, IReadOnlyDictionary<Guid, double> mastery)
    {
        double? Score(Notion n) => mastery.TryGetValue(n.Id, out var s) ? s : null;
        GapNotionDto Dto(Notion n) => new(
            n.Id, n.Title, TutorPromptBuilder.LevelLabel(n.Chapter.SchoolLevel), n.Chapter.Subject.Name, Score(n));

        return gaps.GroupBy(g => g.Root.Id)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.First().Root.Chapter.SchoolLevel).ThenBy(g => g.First().Mastery)
            .Select(g =>
            {
                // The weakest blocked notion is the one to show the path to.
                var blocked = g.OrderBy(x => Score(x.Blocked) ?? 1).ToList();
                var first = blocked[0];
                return new KnowledgeGapDto(
                    Dto(first.Root), first.Path.Select(Dto).ToList(), blocked.Select(x => Dto(x.Blocked)).ToList(),
                    first.Root.Chapter.SchoolLevel < first.Blocked.Chapter.SchoolLevel);
            });
    }
}
