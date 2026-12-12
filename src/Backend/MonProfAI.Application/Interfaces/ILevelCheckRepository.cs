using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>Diagnostics of a subject or a chapter. Every read takes the owner's id.</summary>
public interface ILevelCheckRepository
{
    Task AddAsync(LevelCheck check, CancellationToken cancellationToken = default);

    /// <summary>The diagnostic with its questions and their notions (tracked, to record the answers), if it is his.</summary>
    Task<LevelCheck?> GetOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>His finished diagnostics with their questions, most recent first.</summary>
    Task<IReadOnlyList<LevelCheck>> ListCompletedAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Saves the pending changes (answers, questions asked, the end).</summary>
    Task SaveAsync(CancellationToken cancellationToken = default);
}
