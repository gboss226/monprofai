namespace MonProfAI.Domain.Entities;

/// <summary>
/// One slot of the student's timetable: a class at school every week (« maths, lundi 8 h – 9 h »), a session planned with
/// Paul, or another activity. Either every week (<see cref="Weekly"/>, on <see cref="DayOfWeek"/>) or once (<see cref="Date"/>).
/// </summary>
public class ScheduleEvent
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>One of <see cref="ScheduleEventKinds"/>.</summary>
    public string Kind { get; set; } = ScheduleEventKinds.School;

    public string Title { get; set; } = null!;

    /// <summary>One of <see cref="SchoolSubjects.All"/>, or none (« sport »).</summary>
    public string? Subject { get; set; }

    /// <summary>Where (« salle B12 »), optional.</summary>
    public string? Location { get; set; }

    public bool Weekly { get; set; }

    /// <summary>1 = Monday … 7 = Sunday. For a one-off event, the day of <see cref="Date"/>.</summary>
    public int DayOfWeek { get; set; }

    /// <summary>The day of a one-off event; null when weekly.</summary>
    public DateOnly? Date { get; set; }

    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }

    /// <summary>The bell of the event: the student is reminded <see cref="ReminderMinutes"/> before it starts.</summary>
    public bool Reminder { get; set; }

    public int ReminderMinutes { get; set; } = 15;

    public DateTime CreatedAt { get; set; }
}

public static class ScheduleEventKinds
{
    /// <summary>A class at school (collège, lycée).</summary>
    public const string School = "cours";

    /// <summary>A session planned with Paul, the tutor.</summary>
    public const string Paul = "paul";

    /// <summary>Anything else: homework, sport, music…</summary>
    public const string Other = "autre";

    public static readonly IReadOnlyList<string> All = [School, Paul, Other];
}
