using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>Students' revision cards. Every read takes the owner's id.</summary>
public interface IFlashcardRepository
{
    /// <summary>The student's cards, on one notion or on all of them, in deck order, with their notion.</summary>
    Task<IReadOnlyList<Flashcard>> ListAsync(Guid userId, Guid? notionId, CancellationToken cancellationToken = default);

    /// <summary>Replaces the student's deck on a notion by <paramref name="cards"/>.</summary>
    Task ReplaceDeckAsync(Guid userId, Guid notionId, IReadOnlyList<Flashcard> cards, CancellationToken cancellationToken = default);

    /// <summary>The card if it belongs to the student (tracked, to be changed and saved), or null.</summary>
    Task<Flashcard?> GetOwnedAsync(Guid cardId, Guid userId, CancellationToken cancellationToken = default);

    Task SaveAsync(CancellationToken cancellationToken = default);
}
