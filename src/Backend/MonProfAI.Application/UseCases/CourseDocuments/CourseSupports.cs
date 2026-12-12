using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CourseDocuments;

/// <summary>A chapter under which the student filed his teacher's course: one of the programme, or one of his own.</summary>
/// <param name="Own">One of his own chapters (<see cref="StudentChapter"/>).</param>
public sealed record FiledChapter(Guid Id, bool Own, string Subject, string Title, IReadOnlyList<CourseDocument> Documents);

/// <summary>
/// The teacher's course material a course uses: what was joined to it, and what the student filed under its chapter
/// (the chapter of its notion, the chapter the tutor picked, or the student's own chapter it started from).
/// </summary>
public sealed class CourseSupports
{
    private readonly ICourseDocumentRepository _documents;
    private readonly INotionRepository _notions;
    private readonly IStudentChapterRepository? _chapters;

    public CourseSupports(ICourseDocumentRepository documents, INotionRepository notions, IStudentChapterRepository? chapters)
    {
        _documents = documents;
        _notions = notions;
        _chapters = chapters;
    }

    /// <summary>The documents of a course: those filed under its chapters first, then those joined to it.</summary>
    public async Task<IReadOnlyList<CourseDocument>> ForCourseAsync(Conversation conversation, CancellationToken ct)
    {
        var joined = await _documents.ListForConversationAsync(conversation.Id, ct);
        var chapterId = conversation.SupportChapterId;
        if (chapterId is null && conversation.NotionId is { } notionId)
            chapterId = (await _notions.GetByIdAsync(notionId, ct))?.ChapterId;
        if (chapterId is null && conversation.StudentChapterId is null)
            return joined;

        var filed = (await _documents.ListFiledAsync(conversation.UserId, ct))
            .Where(d => (chapterId is not null && d.ChapterId == chapterId)
                        || (conversation.StudentChapterId is not null && d.StudentChapterId == conversation.StudentChapterId));
        return filed.Concat(joined).ToList();
    }

    /// <summary>The chapters under which the student filed course material, with their documents.</summary>
    public async Task<IReadOnlyList<FiledChapter>> LibraryAsync(Guid userId, CancellationToken ct)
    {
        var filed = await _documents.ListFiledAsync(userId, ct);
        if (filed.Count == 0)
            return [];

        var result = new List<FiledChapter>();
        var own = _chapters is null ? [] : await _chapters.ListAsync(userId, ct);
        foreach (var c in own)
            if (filed.Where(d => d.StudentChapterId == c.Id).ToList() is { Count: > 0 } docs)
                result.Add(new FiledChapter(c.Id, true, c.Subject, c.Title, docs));

        if (filed.Any(d => d.ChapterId is not null))
            foreach (var subject in await _notions.GetReferentialAsync(ct))
                foreach (var c in subject.Chapters)
                    if (filed.Where(d => d.ChapterId == c.Id).ToList() is { Count: > 0 } docs)
                        result.Add(new FiledChapter(c.Id, false, subject.Name, c.Title, docs));
        return result;
    }
}
