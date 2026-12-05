using System.Text;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CourseDocuments;

/// <param name="Characters">Length of the text kept.</param>
/// <param name="Preview">The first words, so the student sees what was read.</param>
/// <param name="Filed">Filed under a chapter (rather than joined to one course): removed from the chapter.</param>
public sealed record CourseDocumentDto(Guid Id, string FileName, string Kind, int? Pages, int Characters, bool Truncated, string Preview, bool Filed = false)
{
    public static CourseDocumentDto From(CourseDocument d) =>
        new(d.Id, d.FileName, d.Kind, d.Pages, d.Text.Length, d.Truncated, CourseDocumentRules.Preview(d.Text), d.IsFiled);
}

/// <summary>
/// A file of the teacher's course, uploaded before or during a course: its text is read (a photo is transcribed by
/// the model) and kept, the file itself is not. It is joined to a course by the next message (<see cref="AttachCourseDocumentsCommand"/>).
/// </summary>
/// <exception cref="CourseDocumentException">Type, size or content not accepted.</exception>
/// <param name="ChapterId">Filed under this chapter of the programme rather than joined to a course.</param>
/// <param name="StudentChapterId">Filed under this chapter of the student's.</param>
public sealed record UploadCourseDocumentCommand(
    Guid UserId, string FileName, string? ContentType, byte[] Content, Guid? ChapterId = null, Guid? StudentChapterId = null)
    : IRequest<CourseDocumentDto>;

public class UploadCourseDocumentCommandHandler : IRequestHandler<UploadCourseDocumentCommand, CourseDocumentDto>
{
    public const string TranscriptionPrompt =
        "Tu recopies fidèlement le texte d'un support de cours de collège ou de lycée photographié : titres, définitions, " +
        "propriétés, exemples, exercices, dans l'ordre de la page. Écris les formules en LaTeX entre $...$. Décris en une ligne " +
        "entre crochets un schéma ou une figure ([Figure : triangle ABC rectangle en A]). N'ajoute ni commentaire ni explication. " +
        "Si l'image ne contient pas de texte de cours, réponds seulement : AUCUN TEXTE.";

    private readonly ICourseDocumentRepository _documents;
    private readonly IDocumentTextExtractor _extractor;
    private readonly IAiChatService _ai;
    private readonly INotionRepository? _notions;
    private readonly IStudentChapterRepository? _chapters;

    public UploadCourseDocumentCommandHandler(
        ICourseDocumentRepository documents, IDocumentTextExtractor extractor, IAiChatService ai,
        INotionRepository? notions = null, IStudentChapterRepository? chapters = null)
    {
        _documents = documents;
        _extractor = extractor;
        _ai = ai;
        _notions = notions;
        _chapters = chapters;
    }

    public async Task<CourseDocumentDto> Handle(UploadCourseDocumentCommand request, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(request.FileName.Trim());
        if (name.Length == 0)
            name = "support";
        if (name.Length > 200)
            name = name[..200];
        var kind = CourseDocumentRules.KindOf(name, request.ContentType)
                   ?? throw new CourseDocumentException($"Ce type de fichier n'est pas accepté. Envoie un {CourseDocumentRules.Accepted}.");
        if (request.Content.Length == 0)
            throw new CourseDocumentException("Le fichier est vide.");
        if (request.Content.Length > CourseDocumentRules.MaxFileBytes)
            throw new CourseDocumentException("Le fichier dépasse 10 Mo. Envoie seulement les pages du chapitre.");
        await CheckChapterAsync(request, cancellationToken);

        ExtractedText extracted;
        if (kind == "image")
        {
            var type = CourseDocumentRules.ImageType(request.Content)
                       ?? throw new CourseDocumentException("Cette image n'est pas lisible. Envoie une photo JPEG, PNG ou WebP.");
            extracted = new ExtractedText(await TranscribeAsync(new AiImage(type, request.Content), cancellationToken), null);
        }
        else
            extracted = _extractor.Extract(kind, request.Content);

        var text = CourseDocumentRules.Clean(extracted.Text);
        if (text.Length < 20 || text.Contains("AUCUN TEXTE"))
            throw new CourseDocumentException(kind == "pdf"
                ? "Je n'ai pas trouvé de texte dans ce PDF (c'est sans doute un scan) : prends les pages en photo et envoie-les."
                : "Je n'ai pas trouvé de texte de cours dans ce fichier.");

        var (kept, truncated) = CourseDocumentRules.Keep(text);
        var document = new CourseDocument
        {
            UserId = request.UserId,
            FileName = name,
            Kind = kind,
            SizeBytes = request.Content.Length,
            Pages = extracted.Pages,
            Text = kept,
            Truncated = truncated,
            ChapterId = request.StudentChapterId is null ? request.ChapterId : null,
            StudentChapterId = request.StudentChapterId,
            CreatedAt = DateTime.UtcNow,
        };
        await _documents.AddAsync(document, cancellationToken);
        return CourseDocumentDto.From(document);
    }

    /// <summary>The chapter to file under exists (his own for a chapter of his) and is not full. Checked before reading the file.</summary>
    private async Task CheckChapterAsync(UploadCourseDocumentCommand request, CancellationToken ct)
    {
        if (request.StudentChapterId is { } own)
        {
            if (_chapters is null || await _chapters.GetOwnedAsync(own, request.UserId, ct) is null)
                throw new CourseDocumentException("Ce chapitre est introuvable.");
        }
        else if (request.ChapterId is { } chapterId)
        {
            var exists = _notions is not null && (await _notions.GetReferentialAsync(ct)).Any(s => s.Chapters.Any(c => c.Id == chapterId));
            if (!exists)
                throw new CourseDocumentException("Ce chapitre est introuvable.");
        }
        else
            return;

        var filed = (await _documents.ListFiledAsync(request.UserId, ct))
            .Count(d => request.StudentChapterId is { } s ? d.StudentChapterId == s : d.ChapterId == request.ChapterId);
        if (filed >= CourseDocumentRules.MaxPerChapter)
            throw new CourseDocumentException($"Un chapitre peut avoir au plus {CourseDocumentRules.MaxPerChapter} supports : supprimes-en un d'abord.");
    }

    private async Task<string> TranscribeAsync(AiImage image, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var request = new AiChatRequest(TranscriptionPrompt,
            new[] { new AiChatMessage(AiChatRole.User, "Recopie ce support de cours.", new[] { image }) });
        await foreach (var chunk in _ai.StreamReplyAsync(request, ct))
            sb.Append(chunk);
        return sb.ToString();
    }
}

/// <summary>
/// Joins uploaded documents to a course (at most <see cref="CourseDocumentRules.MaxPerCourse"/>), when the message
/// that sends them is asked. Returns the names of the documents joined by this call, for the saved message.
/// </summary>
public sealed record AttachCourseDocumentsCommand(Guid UserId, Guid ConversationId, IReadOnlyList<Guid> DocumentIds)
    : IRequest<IReadOnlyList<string>>;

public class AttachCourseDocumentsCommandHandler : IRequestHandler<AttachCourseDocumentsCommand, IReadOnlyList<string>>
{
    private readonly ICourseDocumentRepository _documents;

    public AttachCourseDocumentsCommandHandler(ICourseDocumentRepository documents) => _documents = documents;

    public async Task<IReadOnlyList<string>> Handle(AttachCourseDocumentsCommand request, CancellationToken cancellationToken)
    {
        if (request.DocumentIds.Count == 0)
            return [];
        var owned = await _documents.GetOwnedAsync(request.UserId, request.DocumentIds.Distinct().ToList(), cancellationToken);
        var toAttach = owned.Where(d => d.ConversationId is null && !d.IsFiled).ToList();
        if (toAttach.Count == 0)
            return [];
        var already = (await _documents.ListForConversationAsync(request.ConversationId, cancellationToken)).Count;
        if (already + toAttach.Count > CourseDocumentRules.MaxPerCourse)
            throw new CourseDocumentException($"Un cours peut avoir au plus {CourseDocumentRules.MaxPerCourse} supports.");
        foreach (var d in toAttach)
            d.ConversationId = request.ConversationId;
        await _documents.SaveAsync(cancellationToken);
        return toAttach.Select(d => d.FileName).ToList();
    }
}

/// <summary>Removes a document of the student (and its text). False when it is not his.</summary>
public sealed record DeleteCourseDocumentCommand(Guid UserId, Guid DocumentId) : IRequest<bool>;

public class DeleteCourseDocumentCommandHandler : IRequestHandler<DeleteCourseDocumentCommand, bool>
{
    private readonly ICourseDocumentRepository _documents;

    public DeleteCourseDocumentCommandHandler(ICourseDocumentRepository documents) => _documents = documents;

    public Task<bool> Handle(DeleteCourseDocumentCommand request, CancellationToken cancellationToken) =>
        _documents.DeleteAsync(request.DocumentId, request.UserId, cancellationToken);
}
