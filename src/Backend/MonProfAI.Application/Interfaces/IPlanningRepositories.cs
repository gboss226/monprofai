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

/// <summary>The student's timetable.</summary>
public interface IScheduleRepository
{
    /// <summary>His weekly events, and his one-off events from <paramref name="from"/> on.</summary>
    Task<IReadOnlyList<ScheduleEvent>> ListAsync(Guid userId, DateOnly from, CancellationToken cancellationToken = default);

    Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>One of his events, tracked: change it, then <see cref="SaveAsync"/>.</summary>
    Task<ScheduleEvent?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(ScheduleEvent scheduleEvent, CancellationToken cancellationToken = default);

    Task SaveAsync(CancellationToken cancellationToken = default);

    Task AddRangeAsync(IReadOnlyCollection<ScheduleEvent> events, CancellationToken cancellationToken = default);

    /// <summary>Deletes all his events of one kind (his classes, before importing his timetable again).</summary>
    Task DeleteKindAsync(Guid userId, string kind, CancellationToken cancellationToken = default);

    /// <returns>False when the event is not his.</returns>
    Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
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
