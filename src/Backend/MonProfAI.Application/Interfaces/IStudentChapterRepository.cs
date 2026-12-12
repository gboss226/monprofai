using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>The chapters a student wrote in himself.</summary>
public interface IStudentChapterRepository
{
    /// <summary>His chapters, by subject then oldest first.</summary>
    Task<IReadOnlyList<StudentChapter>> ListAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<StudentChapter?> GetOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);

    Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(StudentChapter chapter, CancellationToken cancellationToken = default);

    /// <summary>Removes the chapter and the course material filed under it. False when it is not his.</summary>
    Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
}
