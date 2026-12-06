namespace MonProfAI.Domain.Entities;

/// <summary>
/// A revision card of one student on one notion: a question on the front, the answer on the back.
/// Reviewed with Leitner boxes: a card he knows moves up a box and comes back later.
/// </summary>
public class Flashcard
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid NotionId { get; set; }
    public Notion Notion { get; set; } = null!;

    /// <summary>Question, in Markdown with LaTeX formulas between $...$.</summary>
    public string Front { get; set; } = null!;

    /// <summary>Answer, same format.</summary>
    public string Back { get; set; } = null!;

    public FlashcardKind Kind { get; set; }

    /// <summary>Position in the deck, from 1.</summary>
    public int Order { get; set; }

    /// <summary>Leitner box, 1 (to review often) to 5 (known).</summary>
    public int Box { get; set; } = 1;

    public DateTime DueAt { get; set; }
    public DateTime? LastReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public enum FlashcardKind
{
    Definition = 0,
    Formula = 1,
    Method = 2,
    Example = 3,
    Pitfall = 4,
}
