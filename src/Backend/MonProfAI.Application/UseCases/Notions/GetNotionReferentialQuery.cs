using MediatR;

namespace MonProfAI.Application.UseCases.Notions;

/// <summary>The notion referential (subjects → chapters → notions), sorted for display.</summary>
public record GetNotionReferentialQuery : IRequest<IReadOnlyList<SubjectDto>>;

public record SubjectDto(Guid Id, string Code, string Name, IReadOnlyList<ChapterDto> Chapters);

/// <param name="SchoolLevel">Enum name, e.g. "Quatrieme", as in the learner profile.</param>
public record ChapterDto(Guid Id, string SchoolLevel, int Order, string Title, IReadOnlyList<NotionDto> Notions);

/// <param name="PrerequisiteIds">Notions to master before this one (for the notion map).</param>
public record NotionDto(Guid Id, int Order, string Title, string? ShortDescription, IReadOnlyList<Guid>? PrerequisiteIds = null);
