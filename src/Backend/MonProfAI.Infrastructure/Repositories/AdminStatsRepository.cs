using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public sealed class AdminStatsRepository(MonProfAIDbContext db) : IAdminStatsRepository
{
    public async Task<IReadOnlyList<StudentMessageRow>> ListStudentMessagesAsync(DateTime fromUtc, CancellationToken ct = default) =>
        await db.Messages.AsNoTracking()
            .Where(m => m.Role == MessageRole.User && m.CreatedAt >= fromUtc && m.Conversation.User.Role == UserRole.Student)
            .Select(m => new StudentMessageRow(m.Conversation.UserId, m.ConversationId, m.CreatedAt))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AiUsage>> ListAiUsageAsync(DateTime fromUtc, CancellationToken ct = default) =>
        await db.AiUsages.AsNoTracking().Where(u => u.CreatedAt >= fromUtc).ToListAsync(ct);

    public async Task<IReadOnlyList<DateTime>> ListStudentSignupsAsync(CancellationToken ct = default) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Student && u.IsActive)
            .Select(u => u.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAiUsageAsync(AiUsage usage, CancellationToken ct = default)
    {
        db.AiUsages.Add(usage);
        await db.SaveChangesAsync(ct);
    }
}
