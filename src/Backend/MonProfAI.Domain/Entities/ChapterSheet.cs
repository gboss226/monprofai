namespace MonProfAI.Domain.Entities;

/// <summary>
/// The course sheet of a chapter (definitions, properties, methods, a worked example), written once by the tutor and
/// shared by every student of that class: it says nothing about one student.
/// </summary>
public class ChapterSheet
{
    public Guid Id { get; set; }

    public Guid ChapterId { get; set; }
    public Chapter Chapter { get; set; } = null!;

    /// <summary>Markdown, formulas in LaTeX between $...$.</summary>
    public string Content { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}
