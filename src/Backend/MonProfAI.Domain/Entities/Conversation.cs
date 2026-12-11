namespace MonProfAI.Domain.Entities;

/// <summary>A tutoring session between a student and the AI tutor, optionally about one notion.</summary>
public class Conversation
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>Notion chosen when the conversation started. Null for a free conversation.</summary>
    public Guid? NotionId { get; set; }
    public Notion? Notion { get; set; }

    public ConversationMode Mode { get; set; }

    /// <summary>The name the student gave the session (« Mes séances »). Null: named after its notion or its plan.</summary>
    public string? Title { get; set; }

    /// <summary>
    /// The chapter of the programme whose filed course material the tutor uses in this course (he picked it, or the
    /// course started from it). Null: the chapter of <see cref="NotionId"/>, if any.
    /// </summary>
    public Guid? SupportChapterId { get; set; }

    /// <summary>The student's own chapter this course is about: the tutor uses its course material.</summary>
    public Guid? StudentChapterId { get; set; }

    /// <summary>The subject the student was in when he started it (« Mathématiques »); null for older conversations.</summary>
    public string? Subject { get; set; }

    /// <summary>The tutor asked the student for his teacher's course: he does not ask again in this course.</summary>
    public bool SupportAsked { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Time of the last message, used to sort the student's history.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// The tutor's summary of a course (what was done, what to go back over), written when he makes the review.
    /// The next course starts from it. Null until then.
    /// </summary>
    public string? Summary { get; set; }
    public DateTime? SummarizedAt { get; set; }

    public ICollection<ConversationMessage> Messages { get; set; } = new List<ConversationMessage>();
}

public enum ConversationMode
{
    /// <summary>Free questions to the tutor, about a notion or not.</summary>
    Chat = 0,
    /// <summary>A guided course: the tutor leads, gives exercises, uses the hint ladder and updates mastery.</summary>
    Course = 1,
}

public enum MessageRole
{
    User = 0,
    Assistant = 1,
}

/// <summary>One message of a <see cref="Conversation"/>, from the student or the tutor.</summary>
public class ConversationMessage
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;

    public MessageRole Role { get; set; }
    public string Content { get; set; } = null!;
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Whiteboard actions drawn by the tutor in this message, as a JSON array (see BoardTools), or null.
    /// Replayed in order to restore the board when the conversation is resumed.
    /// </summary>
    public string? Board { get; set; }
}
