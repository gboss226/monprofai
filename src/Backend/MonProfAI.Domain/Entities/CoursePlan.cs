namespace MonProfAI.Domain.Entities;

/// <summary>What the student came to do, and so the shape of the session's plan.</summary>
public enum CoursePlanType
{
    /// <summary>Learn a notion: diagnostic, lessons on the weak points, guided exercises, flashcards.</summary>
    Notion,
    /// <summary>Solve one exercise: understand, method, guided steps, check, a twin exercise.</summary>
    Exercise,
    /// <summary>A series of exercises of growing difficulty.</summary>
    Practice,
    /// <summary>Prepare a test: quick diagnostic of the chapter, the fragile points, a mock test.</summary>
    Revision,
}

public enum CoursePlanStatus
{
    Active,
    /// <summary>The student changed subject: kept to be offered in a later session.</summary>
    Replaced,
    Done,
}

public enum PlanStepStatus
{
    ToDo,
    InProgress,
    Done,
    Skipped,
}

/// <summary>
/// The plan of a course: built from what the student came to do and his profile, then changed during the session by
/// the tutor (a step added when he is stuck, skipped when it is easy) or by the student himself.
/// </summary>
public class CoursePlan
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;

    public CoursePlanType Type { get; set; }
    public string Title { get; set; } = null!;

    /// <summary>The notion aimed at, when there is one.</summary>
    public Guid? NotionId { get; set; }
    public Notion? Notion { get; set; }

    /// <summary>For an exercise plan: the statement the student brought.</summary>
    public string? ExerciseStatement { get; set; }

    /// <summary>For a revision: the day of the test (« j'ai un DS jeudi »), shown on the home page.</summary>
    public DateOnly? DueDate { get; set; }

    public CoursePlanStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<CoursePlanStep> Steps { get; set; } = new List<CoursePlanStep>();
}

public class CoursePlanStep
{
    public Guid Id { get; set; }

    public Guid PlanId { get; set; }
    public CoursePlan Plan { get; set; } = null!;

    /// <summary>Short identifier used by the tutor and the page ("e1", "e2", …), unique in the plan.</summary>
    public string Key { get; set; } = null!;

    public int Order { get; set; }

    /// <summary>What kind of step: diagnostic, rappel, cours, exemple, exercice_guide, … (see PlanStepKinds).</summary>
    public string Kind { get; set; } = null!;

    public string Title { get; set; } = null!;

    public Guid? NotionId { get; set; }
    public Notion? Notion { get; set; }

    /// <summary>Why this step is in the plan, shown to the student ("Maîtrise à 35 %").</summary>
    public string Reason { get; set; } = null!;

    public PlanStepStatus Status { get; set; }

    /// <summary>How it went, once done (acquis, fragile, non_acquis) or why it was skipped.</summary>
    public string? Result { get; set; }

    /// <summary>Added by the tutor or the student during the session (not in the first plan).</summary>
    public bool AddedDuringSession { get; set; }
}
