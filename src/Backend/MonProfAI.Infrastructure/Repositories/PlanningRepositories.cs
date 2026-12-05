using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class ChapterSheetRepository : IChapterSheetRepository
{
    private readonly MonProfAIDbContext _context;

    public ChapterSheetRepository(MonProfAIDbContext context) => _context = context;

    public Task<ChapterSheet?> GetAsync(Guid chapterId, CancellationToken cancellationToken = default) =>
        _context.ChapterSheets.AsNoTracking().SingleOrDefaultAsync(s => s.ChapterId == chapterId, cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListWrittenAsync(IReadOnlyCollection<Guid> chapterIds, CancellationToken cancellationToken = default) =>
        (await _context.ChapterSheets.Where(s => chapterIds.Contains(s.ChapterId)).Select(s => s.ChapterId).ToListAsync(cancellationToken))
        .ToHashSet();

    public async Task<ChapterSheet> SaveAsync(Guid chapterId, string content, CancellationToken cancellationToken = default)
    {
        var sheet = await _context.ChapterSheets.SingleOrDefaultAsync(s => s.ChapterId == chapterId, cancellationToken);
        if (sheet is null)
        {
            sheet = new ChapterSheet { ChapterId = chapterId };
            _context.ChapterSheets.Add(sheet);
        }
        sheet.Content = content;
        sheet.CreatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return sheet;
    }
}

public class SchoolTestRepository : ISchoolTestRepository
{
    private readonly MonProfAIDbContext _context;

    public SchoolTestRepository(MonProfAIDbContext context) => _context = context;

    public async Task<IReadOnlyList<SchoolTest>> ListAsync(Guid userId, DateOnly from, CancellationToken cancellationToken = default) =>
        await _context.SchoolTests.AsNoTracking()
            .Where(t => t.UserId == userId && t.Date >= from)
            .OrderBy(t => t.Date).ThenBy(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(SchoolTest test, CancellationToken cancellationToken = default)
    {
        _context.SchoolTests.Add(test);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var test = await _context.SchoolTests.SingleOrDefaultAsync(t => t.Id == id && t.UserId == userId, cancellationToken);
        if (test is null)
            return false;
        _context.SchoolTests.Remove(test);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class ScheduleRepository : IScheduleRepository
{
    private readonly MonProfAIDbContext _context;

    public ScheduleRepository(MonProfAIDbContext context) => _context = context;

    public async Task<IReadOnlyList<ScheduleEvent>> ListAsync(Guid userId, DateOnly from, CancellationToken cancellationToken = default) =>
        await _context.ScheduleEvents.AsNoTracking()
            .Where(e => e.UserId == userId && (e.Weekly || e.Date >= from))
            .OrderBy(e => e.DayOfWeek).ThenBy(e => e.Start)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default) =>
        _context.ScheduleEvents.CountAsync(e => e.UserId == userId, cancellationToken);

    public Task<ScheduleEvent?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken = default) =>
        _context.ScheduleEvents.SingleOrDefaultAsync(e => e.Id == id && e.UserId == userId, cancellationToken);

    public async Task AddAsync(ScheduleEvent scheduleEvent, CancellationToken cancellationToken = default)
    {
        _context.ScheduleEvents.Add(scheduleEvent);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => _context.SaveChangesAsync(cancellationToken);

    public async Task AddRangeAsync(IReadOnlyCollection<ScheduleEvent> events, CancellationToken cancellationToken = default)
    {
        if (events.Count == 0)
            return;
        _context.ScheduleEvents.AddRange(events);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteKindAsync(Guid userId, string kind, CancellationToken cancellationToken = default)
    {
        _context.ScheduleEvents.RemoveRange(
            await _context.ScheduleEvents.Where(e => e.UserId == userId && e.Kind == kind).ToListAsync(cancellationToken));
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var e = await GetAsync(id, userId, cancellationToken);
        if (e is null)
            return false;
        _context.ScheduleEvents.Remove(e);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
