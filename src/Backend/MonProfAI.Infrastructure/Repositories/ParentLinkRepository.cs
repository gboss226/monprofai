using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class ParentLinkRepository : IParentLinkRepository
{
    private readonly MonProfAIDbContext _context;

    public ParentLinkRepository(MonProfAIDbContext context) => _context = context;

    public async Task<IReadOnlyList<ParentLink>> ListChildrenAsync(Guid parentId, CancellationToken cancellationToken = default) =>
        await _context.ParentLinks.AsNoTracking().Include(l => l.Child)
            .Where(l => l.ParentId == parentId).OrderBy(l => l.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ParentLink>> ListParentsAsync(Guid childId, CancellationToken cancellationToken = default) =>
        await _context.ParentLinks.AsNoTracking().Include(l => l.Parent)
            .Where(l => l.ChildId == childId).OrderBy(l => l.CreatedAt).ToListAsync(cancellationToken);

    public Task<bool> IsLinkedAsync(Guid parentId, Guid childId, CancellationToken cancellationToken = default) =>
        _context.ParentLinks.AnyAsync(l => l.ParentId == parentId && l.ChildId == childId, cancellationToken);

    public async Task<bool> UnlinkAsync(Guid parentId, Guid childId, CancellationToken cancellationToken = default)
    {
        var link = await _context.ParentLinks.FirstOrDefaultAsync(l => l.ParentId == parentId && l.ChildId == childId, cancellationToken);
        if (link is null)
            return false;
        _context.ParentLinks.Remove(link);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<ParentInvite?> GetInviteAsync(Guid childId, CancellationToken cancellationToken = default) =>
        _context.ParentInvites.AsNoTracking().FirstOrDefaultAsync(i => i.ChildId == childId, cancellationToken);

    public async Task<bool> TryReplaceInviteAsync(ParentInvite invite, CancellationToken cancellationToken = default)
    {
        if (await _context.ParentInvites.AnyAsync(i => i.Code == invite.Code && i.ChildId != invite.ChildId, cancellationToken))
            return false;
        // One row per student, changed in place: two clicks at once cannot leave two codes.
        var mine = await _context.ParentInvites.FirstOrDefaultAsync(i => i.ChildId == invite.ChildId, cancellationToken);
        if (mine is null)
            _context.ParentInvites.Add(invite);
        else
        {
            mine.Code = invite.Code;
            mine.CreatedAt = invite.CreatedAt;
            mine.ExpiresAt = invite.ExpiresAt;
        }
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // The unique indexes: the same code, or the student's other click, was saved in between.
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task DeleteInviteAsync(Guid childId, CancellationToken cancellationToken = default)
    {
        var mine = await _context.ParentInvites.Where(i => i.ChildId == childId).ToListAsync(cancellationToken);
        _context.ParentInvites.RemoveRange(mine);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<ParentInvite?> FindInviteAsync(string code, CancellationToken cancellationToken = default) =>
        _context.ParentInvites.Include(i => i.Child).FirstOrDefaultAsync(i => i.Code == code, cancellationToken);

    public async Task<bool> RedeemAsync(ParentInvite invite, Guid parentId, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        // Same save: the link only exists if this request is the one that used the code up.
        _context.ParentInvites.Remove(invite);
        if (!await IsLinkedAsync(parentId, invite.ChildId, cancellationToken))
            _context.ParentLinks.Add(new ParentLink { ParentId = parentId, ChildId = invite.ChildId, CreatedAt = nowUtc });
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}
