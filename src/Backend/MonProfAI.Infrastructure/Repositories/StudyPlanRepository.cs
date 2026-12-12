using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class StudyPlanRepository : IStudyPlanRepository
{
    private readonly MonProfAIDbContext _context;

    public StudyPlanRepository(MonProfAIDbContext context)
    {
        _context = context;
    }

    public async Task AddDiagnosticAsync(Diagnostic diagnostic, CancellationToken cancellationToken = default)
    {
        _context.Diagnostics.Add(diagnostic);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<Diagnostic?> GetDiagnosticAsync(Guid diagnosticId, Guid userId, CancellationToken cancellationToken = default) =>
        _context.Diagnostics
            .Include(d => d.Questions)
            .ThenInclude(q => q.Notion)
            .FirstOrDefaultAsync(d => d.Id == diagnosticId && d.UserId == userId, cancellationToken);

    public async Task AddPlanAsync(StudyPlan plan, CancellationToken cancellationToken = default)
    {
        _context.StudyPlans.Add(plan);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<StudyPlan?> GetLatestPlanAsync(Guid userId, CancellationToken cancellationToken = default) =>
        _context.StudyPlans
            .AsNoTracking()
            .Include(p => p.Items.OrderBy(i => i.Order))
            .ThenInclude(i => i.Notion)
            .ThenInclude(n => n.Chapter)
            .AsSplitQuery()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<StudyPlan?> GetLatestPlanForAsync(Guid userId, string? subjectCode, CancellationToken cancellationToken = default) =>
        PlansFor(userId, subjectCode).FirstOrDefaultAsync(cancellationToken);

    public Task<StudyPlan?> GetPlanBeforeAsync(Guid userId, string? subjectCode, DateTime before, CancellationToken cancellationToken = default) =>
        PlansFor(userId, subjectCode).Where(p => p.CreatedAt < before).FirstOrDefaultAsync(cancellationToken);

    private IQueryable<StudyPlan> PlansFor(Guid userId, string? subjectCode) =>
        _context.StudyPlans
            .AsNoTracking()
            .Include(p => p.Items.OrderBy(i => i.Order))
            .ThenInclude(i => i.Notion)
            .ThenInclude(n => n.Chapter)
            .AsSplitQuery()
            .Where(p => p.UserId == userId && (subjectCode == null || p.SubjectCodes.Count == 0 || p.SubjectCodes.Contains(subjectCode)))
            .OrderByDescending(p => p.CreatedAt);
}
