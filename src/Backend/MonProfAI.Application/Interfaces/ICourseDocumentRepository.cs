using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

public interface ICourseDocumentRepository
{
    Task AddAsync(CourseDocument document, CancellationToken cancellationToken = default);

    /// <summary>The student's documents among <paramref name="ids"/> (others' are ignored).</summary>
    Task<IReadOnlyList<CourseDocument>> GetOwnedAsync(Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>The documents joined to a course, oldest first.</summary>
    Task<IReadOnlyList<CourseDocument>> ListForConversationAsync(Guid conversationId, CancellationToken cancellationToken = default);

    Task SaveAsync(CancellationToken cancellationToken = default);

    /// <returns>False when the document is not the student's.</returns>
    Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>The student's documents joined to courses on some notions (the course sheets of a chapter).</summary>
    Task<IReadOnlyList<CourseDocument>> ListForNotionsAsync(
        Guid userId, IReadOnlyCollection<Guid> notionIds, CancellationToken cancellationToken = default);

    /// <summary>The course material the student filed under chapters (of the programme or his own), oldest first.</summary>
    Task<IReadOnlyList<CourseDocument>> ListFiledAsync(Guid userId, CancellationToken cancellationToken = default);
}
