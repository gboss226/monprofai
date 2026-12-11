using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>Who follows whom, and the codes students give to their parents.</summary>
public interface IParentLinkRepository
{
    /// <summary>The children of a parent (with their account), in the order they were added.</summary>
    Task<IReadOnlyList<ParentLink>> ListChildrenAsync(Guid parentId, CancellationToken cancellationToken = default);

    /// <summary>The parents following a student (with their account), in the order they were added.</summary>
    Task<IReadOnlyList<ParentLink>> ListParentsAsync(Guid childId, CancellationToken cancellationToken = default);

    Task<bool> IsLinkedAsync(Guid parentId, Guid childId, CancellationToken cancellationToken = default);

    /// <returns>False when they were not linked.</returns>
    Task<bool> UnlinkAsync(Guid parentId, Guid childId, CancellationToken cancellationToken = default);

    /// <summary>The student's code, expired or not; null when he has none.</summary>
    Task<ParentInvite?> GetInviteAsync(Guid childId, CancellationToken cancellationToken = default);

    /// <summary>Saves a code, replacing the student's previous one.</summary>
    /// <returns>False when the code is already someone's.</returns>
    Task<bool> TryReplaceInviteAsync(ParentInvite invite, CancellationToken cancellationToken = default);

    Task DeleteInviteAsync(Guid childId, CancellationToken cancellationToken = default);

    Task<ParentInvite?> FindInviteAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Uses a code up and links the parent (once, if he was already linked).</summary>
    /// <returns>False when someone else used the code in the meantime.</returns>
    Task<bool> RedeemAsync(ParentInvite invite, Guid parentId, DateTime nowUtc, CancellationToken cancellationToken = default);
}
