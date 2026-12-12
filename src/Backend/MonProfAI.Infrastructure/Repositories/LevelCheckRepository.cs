using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class LevelCheckRepository : ILevelCheckRepository
{
    private readonly MonProfAIDbContext _context;

    public LevelCheckRepository(MonProfAIDbContext context) => _context = context;

    public async Task AddAsync(LevelCheck check, CancellationToken cancellationToken = default)
    {
        _context.LevelChecks.Add(check);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<LevelCheck?> GetOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken = default) =>
        _context.LevelChecks
            .Include(c => c.Questions)
            .ThenInclude(q => q.Notion)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<LevelCheck>> ListCompletedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await _context.LevelChecks
            .AsNoTracking()
            .Include(c => c.Questions)
            .Where(c => c.UserId == userId && c.CompletedAt != null)
            .OrderByDescending(c => c.CompletedAt)
            .ToListAsync(cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken = default) => _context.SaveChangesAsync(cancellationToken);
}
