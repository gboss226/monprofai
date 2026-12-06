namespace MonProfAI.Domain.Entities;

/// <summary>A test the student has at school (« contrôle de maths jeudi sur les fractions »), added in his planning.</summary>
public class SchoolTest
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public DateOnly Date { get; set; }

    /// <summary>One of <see cref="SchoolSubjects.All"/>.</summary>
    public string Subject { get; set; } = null!;

    /// <summary>What it is on, in the student's words (« les fractions »).</summary>
    public string Topic { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}
