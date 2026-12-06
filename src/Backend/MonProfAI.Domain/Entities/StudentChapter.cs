namespace MonProfAI.Domain.Entities;

/// <summary>
/// A chapter the student writes in himself: the one his teacher is doing, named his way or outside the programme. The
/// teacher's course material is filed under it (<see cref="CourseDocument.StudentChapterId"/>) and the tutor builds the
/// course on it.
/// </summary>
public class StudentChapter
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>A subject of the questionnaire (<see cref="SchoolSubjects.All"/>).</summary>
    public string Subject { get; set; } = null!;

    public string Title { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}
