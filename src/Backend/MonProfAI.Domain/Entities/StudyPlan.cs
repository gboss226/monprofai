namespace MonProfAI.Domain.Entities;

/// <summary>
/// A short quiz on the notions of the student's class, taken before his study plan is made.
/// Its answers set a first mastery for the notions he never worked on.
/// </summary>
public class Diagnostic
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public ICollection<DiagnosticQuestion> Questions { get; set; } = new List<DiagnosticQuestion>();
}

/// <summary>One multiple-choice question of a <see cref="Diagnostic"/>, on one notion.</summary>
public class DiagnosticQuestion
{
    public Guid Id { get; set; }

    public Guid DiagnosticId { get; set; }
    public Diagnostic Diagnostic { get; set; } = null!;

    public Guid NotionId { get; set; }
    public Notion Notion { get; set; } = null!;

    public int Order { get; set; }
    public string Question { get; set; } = null!;

    /// <summary>The choices, as a JSON array of strings.</summary>
    public string ChoicesJson { get; set; } = null!;

    /// <summary>Index of the right choice. Never sent to the page before the answer.</summary>
    public int CorrectIndex { get; set; }

    public string Explanation { get; set; } = null!;

    /// <summary>The student's choice; -1 for "je ne sais pas"; null until he answers.</summary>
    public int? AnswerIndex { get; set; }
}

/// <summary>The student's study plan: notions to work on, week by week. Only the latest one is shown.</summary>
public class StudyPlan
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid? DiagnosticId { get; set; }
    public Diagnostic? Diagnostic { get; set; }

    public int SessionsPerWeek { get; set; }
    public int SessionMinutes { get; set; }

    /// <summary>What the student is aiming at, in his words (a test on Friday, the brevet…). Optional.</summary>
    public string? Goal { get; set; }

    /// <summary>The subjects the plan is for (codes, e.g. « maths »). Empty: all his subjects.</summary>
    public List<string> SubjectCodes { get; set; } = new();

    /// <summary>
    /// The notions the student moved in his plan, in the order he wants them (first: first); the others come after, as
    /// the plan decides. Kept from week to week when the plan is made again.
    /// </summary>
    public List<Guid> NotionOrder { get; set; } = new();

    public DateTime CreatedAt { get; set; }

    public ICollection<StudyPlanItem> Items { get; set; } = new List<StudyPlanItem>();
}

/// <summary>One session of a <see cref="StudyPlan"/>: a notion to work on during a given week.</summary>
public class StudyPlanItem
{
    public Guid Id { get; set; }

    public Guid StudyPlanId { get; set; }
    public StudyPlan StudyPlan { get; set; } = null!;

    /// <summary>Week of the plan, from 1.</summary>
    public int Week { get; set; }

    /// <summary>Position in the whole plan, from 1.</summary>
    public int Order { get; set; }

    public Guid NotionId { get; set; }
    public Notion Notion { get; set; } = null!;

    public int Minutes { get; set; }
    public string Reason { get; set; } = null!;

    /// <summary>Mastery when the plan was made (null: never worked on). The session is done when it has grown enough.</summary>
    public double? MasteryAtStart { get; set; }
}
