namespace MonProfAI.Domain.Entities;

/// <summary>
/// The course material of the student's teacher (a PDF, a Word file, a photo of the handout), joined to a course so
/// that the tutor follows it. Only the extracted text is kept, never the file itself.
/// </summary>
public class CourseDocument
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>The course it is joined to; null between the upload and the first message that sends it.</summary>
    public Guid? ConversationId { get; set; }
    public Conversation? Conversation { get; set; }

    public string FileName { get; set; } = null!;

    /// <summary>pdf, docx, texte or image.</summary>
    public string Kind { get; set; } = null!;

    public int SizeBytes { get; set; }

    /// <summary>Pages of a PDF; null otherwise.</summary>
    public int? Pages { get; set; }

    /// <summary>The text of the document (for a photo: its transcription), cut at <c>CourseDocumentRules.MaxStoredChars</c>.</summary>
    public string Text { get; set; } = null!;

    /// <summary>The text was longer than what is kept.</summary>
    public bool Truncated { get; set; }

    public DateTime CreatedAt { get; set; }
}
