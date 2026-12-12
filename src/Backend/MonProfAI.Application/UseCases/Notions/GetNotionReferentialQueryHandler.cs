using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Programme;

namespace MonProfAI.Application.UseCases.Notions;

public class GetNotionReferentialQueryHandler : IRequestHandler<GetNotionReferentialQuery, IReadOnlyList<SubjectDto>>
{
    private readonly INotionRepository _notionRepository;
    private readonly ILearnerProfileRepository? _profiles;

    public GetNotionReferentialQueryHandler(INotionRepository notionRepository, ILearnerProfileRepository? profiles = null)
    {
        _notionRepository = notionRepository;
        _profiles = profiles;
    }

    public async Task<IReadOnlyList<SubjectDto>> Handle(
        GetNotionReferentialQuery request, CancellationToken cancellationToken)
    {
        var subjects = await _notionRepository.GetReferentialAsync(cancellationToken);
        var scope = request.UserId is { } userId && _profiles is not null
            ? StudentScope.From(await _profiles.GetByUserIdAsync(userId))
            : StudentScope.Everything;

        return subjects
            .Where(scope.HasSubject)
            .Select(s => new SubjectDto(
                s.Id,
                s.Code,
                s.Name,
                s.Chapters
                    .Where(c => scope.Level is not { } level || c.SchoolLevel <= level)
                    .OrderBy(c => c.SchoolLevel)
                    .ThenBy(c => c.Order)
                    .Select(c => new ChapterDto(
                        c.Id,
                        c.SchoolLevel.ToString(),
                        c.Order,
                        c.Title,
                        c.Notions
                            .OrderBy(n => n.Order)
                            .Select(n => new NotionDto(n.Id, n.Order, n.Title, n.ShortDescription,
                                n.Prerequisites.Select(p => p.PrerequisiteNotionId).ToList()))
                            .ToList()))
                    .ToList()))
            .Where(s => s.Chapters.Count > 0)
            .ToList();
    }
}
