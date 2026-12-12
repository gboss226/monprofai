using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>A message a student sent (to Paul), for counting active students and sessions.</summary>
public sealed record StudentMessageRow(Guid UserId, Guid ConversationId, DateTime CreatedAt);

/// <summary>Reads what the administrator's statistics need, across all accounts.</summary>
public interface IAdminStatsRepository
{
    /// <summary>The messages students sent since <paramref name="fromUtc"/> (not the tutor's, not other roles').</summary>
    Task<IReadOnlyList<StudentMessageRow>> ListStudentMessagesAsync(DateTime fromUtc, CancellationToken ct = default);

    /// <summary>The AI calls made since <paramref name="fromUtc"/>.</summary>
    Task<IReadOnlyList<AiUsage>> ListAiUsageAsync(DateTime fromUtc, CancellationToken ct = default);

    /// <summary>When each active student account was created.</summary>
    Task<IReadOnlyList<DateTime>> ListStudentSignupsAsync(CancellationToken ct = default);

    Task AddAiUsageAsync(AiUsage usage, CancellationToken ct = default);
}
