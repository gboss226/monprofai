using MonProfAI.Application.UseCases.Admin.Users;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>Reads and changes accounts for the administrator, across all users.</summary>
public interface IAdminUserRepository
{
    /// <summary>One page of accounts, most recent first.</summary>
    /// <param name="search">Part of the name or the email (case ignored).</param>
    Task<AdminUserPageDto> ListAsync(
        string? search, UserRole? role, bool? active, int page, int pageSize, DateTime since, CancellationToken ct = default);

    /// <summary>Everything the admin sees of one account; null when it does not exist.</summary>
    Task<AdminUserDetailDto?> GetDetailAsync(Guid id, DateTime since, CancellationToken ct = default);

    /// <summary>The account itself, tracked, to change it.</summary>
    Task<User?> GetAsync(Guid id, CancellationToken ct = default);

    Task<bool> EmailTakenAsync(string email, Guid? exceptId, CancellationToken ct = default);

    Task AddAsync(User user, Domain.Entities.LearnerProfile? profile, CancellationToken ct = default);

    /// <summary>Deletes the account and, through the database's cascades, everything that belongs to it.</summary>
    Task DeleteAsync(User user, CancellationToken ct = default);

    Task SaveAsync(CancellationToken ct = default);

    Task AddAuditAsync(AdminAuditEntry entry, CancellationToken ct = default);

    /// <summary>The latest entries, newest first; only those about one account when <paramref name="targetUserId"/> is given.</summary>
    Task<IReadOnlyList<AdminAuditEntry>> ListAuditAsync(Guid? targetUserId, int take, CancellationToken ct = default);
}

/// <summary>
/// Accounts deleted while some of their sessions may still be open: those sessions are refused although the account,
/// gone from the database, can no longer be checked.
/// </summary>
public interface IRevokedAccounts
{
    void Add(Guid userId);

    bool Contains(Guid userId);
}
