using MediatR;

namespace MonProfAI.Application.UseCases.Notions;

/// <summary>
/// The notion referential (subjects → chapters → notions), sorted for display. With <see cref="UserId"/>, only what the
/// student's questionnaire says he studies: his subjects, in his class and the earlier ones (to go back over them).
/// </summary>
public record GetNotionReferentialQuery(Guid? UserId = null) : IRequest<IReadOnlyList<SubjectDto>>;

public record SubjectDto(Guid Id, string Code, string Name, IReadOnlyList<ChapterDto> Chapters);

/// <param name="SchoolLevel">Enum name, e.g. "Quatrieme", as in the learner profile.</param>
public record ChapterDto(Guid Id, string SchoolLevel, int Order, string Title, IReadOnlyList<NotionDto> Notions);

/// <param name="PrerequisiteIds">Notions to master before this one (for the notion map).</param>
public record NotionDto(Guid Id, int Order, string Title, string? ShortDescription, IReadOnlyList<Guid>? PrerequisiteIds = null);
