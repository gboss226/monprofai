using FluentValidation;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CourseDocuments;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.StudentChapters;

/// <summary>A chapter the student cannot add, with the reason he is shown.</summary>
public sealed class StudentChapterException(string message) : Exception(message);

/// <summary>One of the student's own chapters and the teacher's course material filed under it.</summary>
public sealed record StudentChapterDto(Guid Id, string Subject, string Title, DateTime CreatedAt, IReadOnlyList<CourseDocumentDto> Documents);

public static class StudentChapterRules
{
    public const int MaxChapters = 60;
    public const int MaxTitle = 120;
}

// ---------- List ----------

public sealed record ListStudentChaptersQuery(Guid UserId) : IRequest<IReadOnlyList<StudentChapterDto>>;

public class ListStudentChaptersQueryHandler : IRequestHandler<ListStudentChaptersQuery, IReadOnlyList<StudentChapterDto>>
{
    private readonly IStudentChapterRepository _chapters;
    private readonly ICourseDocumentRepository _documents;

    public ListStudentChaptersQueryHandler(IStudentChapterRepository chapters, ICourseDocumentRepository documents)
    {
        _chapters = chapters;
        _documents = documents;
    }

    public async Task<IReadOnlyList<StudentChapterDto>> Handle(ListStudentChaptersQuery request, CancellationToken cancellationToken)
    {
        var chapters = await _chapters.ListAsync(request.UserId, cancellationToken);
        if (chapters.Count == 0)
            return [];
        var filed = await _documents.ListFiledAsync(request.UserId, cancellationToken);
        return chapters.Select(c => new StudentChapterDto(c.Id, c.Subject, c.Title, c.CreatedAt,
            filed.Where(d => d.StudentChapterId == c.Id).Select(CourseDocumentDto.From).ToList())).ToList();
    }
}

// ---------- Create ----------

/// <exception cref="StudentChapterException">He already has <see cref="StudentChapterRules.MaxChapters"/> chapters.</exception>
public sealed record CreateStudentChapterCommand(Guid UserId, string Subject, string Title) : IRequest<StudentChapterDto>;

public class CreateStudentChapterCommandValidator : AbstractValidator<CreateStudentChapterCommand>
{
    public CreateStudentChapterCommandValidator()
    {
        RuleFor(x => x.Subject)
            .Must(s => s is not null && SchoolSubjects.All.Contains(s)).WithMessage("Choisis la matière du chapitre");
        RuleFor(x => x.Title)
            .Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Donne un titre au chapitre")
            .Must(t => t is null || t.Trim().Length <= StudentChapterRules.MaxTitle)
                .WithMessage($"Le titre ne doit pas dépasser {StudentChapterRules.MaxTitle} caractères");
    }
}

public class CreateStudentChapterCommandHandler : IRequestHandler<CreateStudentChapterCommand, StudentChapterDto>
{
    private readonly IStudentChapterRepository _chapters;

    public CreateStudentChapterCommandHandler(IStudentChapterRepository chapters) => _chapters = chapters;

    public async Task<StudentChapterDto> Handle(CreateStudentChapterCommand request, CancellationToken cancellationToken)
    {
        if (await _chapters.CountAsync(request.UserId, cancellationToken) >= StudentChapterRules.MaxChapters)
            throw new StudentChapterException($"Tu as déjà {StudentChapterRules.MaxChapters} chapitres : supprimes-en un d'abord.");
        var chapter = new StudentChapter
        {
            UserId = request.UserId,
            Subject = request.Subject,
            Title = string.Join(' ', request.Title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
            CreatedAt = DateTime.UtcNow,
        };
        await _chapters.AddAsync(chapter, cancellationToken);
        return new StudentChapterDto(chapter.Id, chapter.Subject, chapter.Title, chapter.CreatedAt, []);
    }
}

// ---------- Delete ----------

/// <summary>Removes one of his chapters and the course material filed under it. False when it is not his.</summary>
public sealed record DeleteStudentChapterCommand(Guid UserId, Guid ChapterId) : IRequest<bool>;

public class DeleteStudentChapterCommandHandler : IRequestHandler<DeleteStudentChapterCommand, bool>
{
    private readonly IStudentChapterRepository _chapters;

    public DeleteStudentChapterCommandHandler(IStudentChapterRepository chapters) => _chapters = chapters;

    public Task<bool> Handle(DeleteStudentChapterCommand request, CancellationToken cancellationToken) =>
        _chapters.DeleteAsync(request.ChapterId, request.UserId, cancellationToken);
}
