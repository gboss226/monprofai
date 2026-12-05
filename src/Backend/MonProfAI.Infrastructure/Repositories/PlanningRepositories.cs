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
