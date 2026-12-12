using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Admin.Users;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public sealed class AdminUserRepository(MonProfAIDbContext db) : IAdminUserRepository
{
    public async Task<AdminUserPageDto> ListAsync(
        string? search, UserRole? role, bool? active, int page, int pageSize, DateTime since, CancellationToken ct = default)
    {
        var query = db.Users.AsNoTracking();
        if (search is not null)
        {
            var pattern = $"%{search.ToLower().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(u => EF.Functions.Like(u.FullName.ToLower(), pattern, "\\") || EF.Functions.Like(u.Email.ToLower(), pattern, "\\"));
        }
        if (role is { } r)
            query = query.Where(u => u.Role == r);
        if (active is { } a)
            query = query.Where(u => u.IsActive == a);

        var total = await query.CountAsync(ct);
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new { u.Id, u.FullName, u.Email, u.Role, u.IsActive, u.CreatedAt })
            .ToListAsync(ct);

        var ids = users.Select(u => u.Id).ToList();
        var profiles = await db.LearnerProfiles.AsNoTracking()
            .Where(p => ids.Contains(p.UserId) && p.OnboardingCompleted)
            .Select(p => new { p.UserId, p.SchoolLevel })
            .ToDictionaryAsync(p => p.UserId, p => p.SchoolLevel, ct);
        var activity = await db.Messages.AsNoTracking()
            .Where(m => m.Role == MessageRole.User && ids.Contains(m.Conversation.UserId))
            .GroupBy(m => m.Conversation.UserId)
            .Select(g => new { UserId = g.Key, Last = g.Max(m => m.CreatedAt), Recent = g.Count(m => m.CreatedAt >= since) })
            .ToDictionaryAsync(x => x.UserId, ct);
        var costs = await db.AiUsages.AsNoTracking()
            .Where(u => u.UserId != null && ids.Contains(u.UserId.Value) && u.CreatedAt >= since)
            .GroupBy(u => u.UserId!.Value)
            .Select(g => new { UserId = g.Key, Cost = g.Sum(u => u.CostUsd ?? 0m) })
            .ToDictionaryAsync(x => x.UserId, x => x.Cost, ct);

        var rows = users.Select(u => new AdminUserRowDto(
            u.Id, u.FullName, u.Email, u.Role.ToString(), u.IsActive, u.CreatedAt,
            profiles.TryGetValue(u.Id, out var level) ? TutorPromptBuilder.LevelLabel(level) : null,
            activity.TryGetValue(u.Id, out var act) ? act.Last : null,
            act?.Recent ?? 0,
            Math.Round(costs.GetValueOrDefault(u.Id), 4))).ToList();
        return new AdminUserPageDto(rows, total, page, pageSize);
    }

    public async Task<AdminUserDetailDto?> GetDetailAsync(Guid id, DateTime since, CancellationToken ct = default)
    {
        if (await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct) is not { } user)
            return null;

        var profile = await db.LearnerProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == id, ct);
        var parents = await db.ParentLinks.AsNoTracking().Where(l => l.ChildId == id)
            .Select(l => new AdminLinkedUserDto(l.ParentId, l.Parent.FullName, l.Parent.Email)).ToListAsync(ct);
        var children = await db.ParentLinks.AsNoTracking().Where(l => l.ParentId == id)
            .Select(l => new AdminLinkedUserDto(l.ChildId, l.Child.FullName, l.Child.Email)).ToListAsync(ct);

        var studentMessages = db.Messages.AsNoTracking().Where(m => m.Role == MessageRole.User && m.Conversation.UserId == id);
        var lastActivity = await studentMessages.MaxAsync(m => (DateTime?)m.CreatedAt, ct);
        var messageCount = await studentMessages.CountAsync(ct);
        var messages30 = await studentMessages.CountAsync(m => m.CreatedAt >= since, ct);
        var conversationCount = await db.Conversations.CountAsync(c => c.UserId == id, ct);
        var exerciseCount = await db.Exercises.CountAsync(e => e.UserId == id, ct);
        var flashcardCount = await db.Flashcards.CountAsync(f => f.UserId == id, ct);
        var usage = db.AiUsages.AsNoTracking().Where(u => u.UserId == id);
        var cost30 = await usage.Where(u => u.CreatedAt >= since).SumAsync(u => u.CostUsd ?? 0m, ct);
        var costTotal = await usage.SumAsync(u => u.CostUsd ?? 0m, ct);

        var conversations = await db.Conversations.AsNoTracking()
            .Where(c => c.UserId == id)
            .OrderByDescending(c => c.UpdatedAt)
            .Take(10)
            .Select(c => new
            {
                c.Id, c.Title, Notion = c.Notion != null ? c.Notion.Title : null, c.Mode, c.UpdatedAt, Messages = c.Messages.Count,
            })
            .ToListAsync(ct);
        var journal = await ListAuditAsync(id, 20, ct);

        return new AdminUserDetailDto(
            user.Id, user.FullName, user.Email, user.Role.ToString(), user.IsActive, user.CreatedAt, user.UpdatedAt,
            user.SessionsRevokedAt,
            profile is { OnboardingCompleted: true } ? TutorPromptBuilder.LevelLabel(profile.SchoolLevel) : null,
            profile?.OnboardingCompleted ?? false,
            profile?.StrugglingSubjects ?? [],
            parents, children, lastActivity, conversationCount, messageCount, messages30, exerciseCount, flashcardCount,
            Math.Round(cost30, 4), Math.Round(costTotal, 4),
            conversations.Select(c => new AdminConversationDto(
                c.Id, c.Title ?? c.Notion ?? (c.Mode == ConversationMode.Course ? "Cours" : "Question libre"),
                c.Mode == ConversationMode.Course ? "Cours" : "Question", c.UpdatedAt, c.Messages)).ToList(),
            journal.Select(AdminUserQueryHandler.ToDto).ToList());
    }

    public Task<User?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);

    public Task<bool> EmailTakenAsync(string email, Guid? exceptId, CancellationToken ct = default)
    {
        var lower = email.ToLower();
        return db.Users.AnyAsync(u => u.Email.ToLower() == lower && u.Id != exceptId, ct);
    }

    public async Task AddAsync(User user, LearnerProfile? profile, CancellationToken ct = default)
    {
        db.Users.Add(user);
        if (profile is not null)
            db.LearnerProfiles.Add(profile);
        await Task.CompletedTask;
    }

    public async Task DeleteAsync(User user, CancellationToken ct = default)
    {
        // Every table that belongs to an account (conversations, profile, links with parents…) cascades from Users.
        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task AddAuditAsync(AdminAuditEntry entry, CancellationToken ct = default)
    {
        db.AdminAuditEntries.Add(entry);
        await Task.CompletedTask;
    }

    public async Task<IReadOnlyList<AdminAuditEntry>> ListAuditAsync(Guid? targetUserId, int take, CancellationToken ct = default)
    {
        var query = db.AdminAuditEntries.AsNoTracking();
        if (targetUserId is { } id)
            query = query.Where(e => e.TargetUserId == id);
        return await query.OrderByDescending(e => e.CreatedAt).Take(take).ToListAsync(ct);
    }
}
