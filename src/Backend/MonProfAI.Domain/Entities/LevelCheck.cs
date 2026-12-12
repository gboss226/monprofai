namespace MonProfAI.Domain.Entities;

/// <summary>
/// A diagnostic on one subject or one chapter: two questions per notion, the second easier or harder depending on the
/// first. It says which notions are mastered, fragile or to review, and what kind of mistakes the student makes.
/// </summary>
public class LevelCheck
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>The subject tested (its code), for a whole subject or one of its chapters.</summary>
    public string SubjectCode { get; set; } = null!;

    /// <summary>The chapter tested; null for the whole subject.</summary>
    public Guid? ChapterId { get; set; }

    /// <summary>« Mathématiques » or « Fractions », as shown.</summary>
    public string Title { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public ICollection<LevelCheckQuestion> Questions { get; set; } = new List<LevelCheckQuestion>();
}

/// <summary>
/// One question of a <see cref="LevelCheck"/>: three are written per notion (easy, medium, hard) and two are asked.
/// </summary>
public class LevelCheckQuestion
{
    public Guid Id { get; set; }

    public Guid LevelCheckId { get; set; }
    public LevelCheck LevelCheck { get; set; } = null!;

    public Guid NotionId { get; set; }
    public Notion Notion { get; set; } = null!;

    /// <summary>Position of the notion in the diagnostic, from 1.</summary>
    public int NotionOrder { get; set; }

    /// <summary>
    /// Set when the notion is not one he asked to test but a prerequisite checked after a failure: the notion it was
    /// checked for (the failed one, or the failed prerequisite above it).
    /// </summary>
    public Guid? ProbeForNotionId { get; set; }

    /// <summary>1 easy, 2 medium (asked first), 3 hard.</summary>
    public int Difficulty { get; set; }

    /// <summary>« qcm » or « courte » (a short answer Paul corrects).</summary>
    public string Kind { get; set; } = null!;

    public string Question { get; set; } = null!;

    /// <summary>For a qcm: the choices, as a JSON array of strings.</summary>
    public string? ChoicesJson { get; set; }

    /// <summary>For a qcm: the kind of mistake behind each wrong choice (JSON array, « » for the right one).</summary>
    public string? ChoiceErrorsJson { get; set; }

    /// <summary>For a qcm: index of the right choice. Never sent before the answer.</summary>
    public int? CorrectIndex { get; set; }

    /// <summary>For a short answer: the expected one. Never sent before the answer.</summary>
    public string? ExpectedAnswer { get; set; }

    public string Explanation { get; set; } = null!;

    /// <summary>When it was asked (1, 2…); null while it is not.</summary>
    public int? AskedOrder { get; set; }

    /// <summary>His answer as written or chosen; « Je ne sais pas »; null until he answers.</summary>
    public string? Answer { get; set; }

    /// <summary>For a qcm: the index he chose, -1 for « je ne sais pas ».</summary>
    public int? AnswerIndex { get; set; }

    public bool? Correct { get; set; }

    /// <summary>notion, methode, calcul or etourderie; null when right or « je ne sais pas ».</summary>
    public string? ErrorType { get; set; }

    /// <summary>Paul's comment on a short answer.</summary>
    public string? Feedback { get; set; }
}
