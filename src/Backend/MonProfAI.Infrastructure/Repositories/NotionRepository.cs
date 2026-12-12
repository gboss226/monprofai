using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class NotionRepository : INotionRepository
{
    private readonly MonProfAIDbContext _context;

    public NotionRepository(MonProfAIDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Subject>> GetReferentialAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Subjects
            .AsNoTracking()
            .Include(s => s.Chapters)
            .ThenInclude(c => c.Notions)
            .ThenInclude(n => n.Prerequisites)
            .AsSplitQuery()
            .OrderBy(s => s.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<Notion?> GetByIdAsync(Guid notionId, CancellationToken cancellationToken = default)
    {
        return _context.Notions
            .AsNoTracking()
            .Include(n => n.Chapter)
            .ThenInclude(c => c.Subject)
            .Include(n => n.Prerequisites)
            .ThenInclude(p => p.PrerequisiteNotion)
            .AsSplitQuery()
            .FirstOrDefaultAsync(n => n.Id == notionId, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, NotionMastery>> GetMasteriesAsync(
        Guid userId, IReadOnlyCollection<Guid> notionIds, CancellationToken cancellationToken = default)
    {
        return await _context.NotionMasteries
            .AsNoTracking()
            .Where(m => m.UserId == userId && notionIds.Contains(m.NotionId))
            .ToDictionaryAsync(m => m.NotionId, cancellationToken);
    }

    public async Task SetMasteriesAsync(
        Guid userId, IReadOnlyDictionary<Guid, double> scores, CancellationToken cancellationToken = default)
    {
        var ids = scores.Keys.ToList();
        var existing = await _context.NotionMasteries
            .Where(m => m.UserId == userId && ids.Contains(m.NotionId))
            .ToDictionaryAsync(m => m.NotionId, cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var (notionId, score) in scores)
        {
            if (!existing.TryGetValue(notionId, out var mastery))
            {
                mastery = new NotionMastery { UserId = userId, NotionId = notionId, CreatedAt = now };
                _context.NotionMasteries.Add(mastery);
            }
            mastery.MasteryScore = Math.Clamp(score, 0, 1);
            mastery.LastActivity = now;
        }
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NotionMastery>> GetAllMasteriesAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        return await _context.NotionMasteries
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .ToListAsync(cancellationToken);
    }
}
