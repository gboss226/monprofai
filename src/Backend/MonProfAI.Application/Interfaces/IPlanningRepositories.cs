using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>The course sheets of chapters, shared by every student.</summary>
public interface IChapterSheetRepository
{
    Task<ChapterSheet?> GetAsync(Guid chapterId, CancellationToken cancellationToken = default);

    /// <summary>The chapters among <paramref name="chapterIds"/> that already have a sheet.</summary>
    Task<IReadOnlySet<Guid>> ListWrittenAsync(IReadOnlyCollection<Guid> chapterIds, CancellationToken cancellationToken = default);

    /// <summary>Saves the sheet of a chapter, replacing the previous one.</summary>
    Task<ChapterSheet> SaveAsync(Guid chapterId, string content, CancellationToken cancellationToken = default);
}

/// <summary>The tests the student adds to his planning.</summary>
public interface ISchoolTestRepository
{
    /// <summary>His tests from <paramref name="from"/> on, soonest first.</summary>
    Task<IReadOnlyList<SchoolTest>> ListAsync(Guid userId, DateOnly from, CancellationToken cancellationToken = default);

    Task AddAsync(SchoolTest test, CancellationToken cancellationToken = default);

    /// <returns>False when the test is not his.</returns>
    Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
}
