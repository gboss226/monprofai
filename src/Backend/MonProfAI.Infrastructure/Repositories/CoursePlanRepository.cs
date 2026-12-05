using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class CoursePlanRepository : ICoursePlanRepository
{
    private readonly MonProfAIDbContext _context;

    public CoursePlanRepository(MonProfAIDbContext context)
    {
        _context = context;
    }

    public Task<CoursePlan?> GetCurrentAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default) =>
        WithSteps(_context.CoursePlans)
            .Where(p => p.ConversationId == conversationId && p.UserId == userId && p.Status != CoursePlanStatus.Replaced)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<CoursePlan?> GetOwnedAsync(Guid planId, Guid userId, CancellationToken cancellationToken = default) =>
        WithSteps(_context.CoursePlans)
            .FirstOrDefaultAsync(p => p.Id == planId && p.UserId == userId, cancellationToken);

    public async Task AddAsync(CoursePlan plan, CancellationToken cancellationToken = default)
    {
        _context.CoursePlans.Add(plan);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<CoursePlan?> GetLatestUnfinishedAsync(Guid userId, Guid excludeConversationId, CancellationToken cancellationToken = default) =>
        _context.CoursePlans
            .AsNoTracking()
            .Include(p => p.Steps.OrderBy(s => s.Order))
            .Include(p => p.Notion)
            .Where(p => p.UserId == userId && p.ConversationId != excludeConversationId && p.Status != CoursePlanStatus.Done
                        && p.Steps.Any(s => s.Status == PlanStepStatus.ToDo || s.Status == PlanStepStatus.InProgress))
            .OrderByDescending(p => p.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<CoursePlan?> GetNextTestAsync(Guid userId, DateOnly today, CancellationToken cancellationToken = default) =>
        _context.CoursePlans
            .AsNoTracking()
            .Include(p => p.Notion!).ThenInclude(n => n.Chapter)
            .Where(p => p.UserId == userId && p.DueDate != null && p.DueDate >= today)
            .OrderBy(p => p.DueDate).ThenByDescending(p => p.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken = default) => _context.SaveChangesAsync(cancellationToken);

    private static IQueryable<CoursePlan> WithSteps(IQueryable<CoursePlan> plans) => plans
        .Include(p => p.Steps.OrderBy(s => s.Order))
        .ThenInclude(s => s.Notion)
        .Include(p => p.Notion);
}
