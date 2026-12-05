using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

public interface INotionRepository
{
    /// <summary>Every subject with its chapters and their notions, in display order.</summary>
    Task<IReadOnlyList<Subject>> GetReferentialAsync(CancellationToken cancellationToken = default);

    /// <summary>A notion with its chapter, subject and prerequisite notions, or null.</summary>
    Task<Notion?> GetByIdAsync(Guid notionId, CancellationToken cancellationToken = default);

    /// <summary>The student's mastery of the given notions, by notion id. Notions never worked on are absent.</summary>
    Task<IReadOnlyDictionary<Guid, NotionMastery>> GetMasteriesAsync(
        Guid userId, IReadOnlyCollection<Guid> notionIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the student's mastery of the given notions to the given scores (from a diagnostic), creating the missing
    /// ones. The count of finished exercises does not change.
    /// </summary>
    Task SetMasteriesAsync(Guid userId, IReadOnlyDictionary<Guid, double> scores, CancellationToken cancellationToken = default);

    /// <summary>Every mastery of the student (one per notion worked on).</summary>
    Task<IReadOnlyList<NotionMastery>> GetAllMasteriesAsync(Guid userId, CancellationToken cancellationToken = default);
}
