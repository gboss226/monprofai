using System.Globalization;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Planning;

/// <summary>An event of the timetable that cannot be saved, with the reason the student is shown.</summary>
public sealed class ScheduleException(string message) : Exception(message);

/// <summary>What the student fills in for an event. Times are « HH:mm ».</summary>
public sealed record ScheduleEventInput(
    string? Kind, string? Title, string? Subject, string? Location, bool Weekly, int? DayOfWeek, DateOnly? Date,
    string? Start, string? End, bool Reminder, int? ReminderMinutes);

public sealed record ScheduleEventDto(
    Guid Id, string Kind, string Title, string? Subject, string? Location, bool Weekly, int DayOfWeek, DateOnly? Date,
    string Start, string End, bool Reminder, int ReminderMinutes)
{
    public static ScheduleEventDto From(ScheduleEvent e) => new(
        e.Id, e.Kind, e.Title, e.Subject, e.Location, e.Weekly, e.DayOfWeek, e.Date,
        e.Start.ToString("HH:mm", CultureInfo.InvariantCulture), e.End.ToString("HH:mm", CultureInfo.InvariantCulture),
        e.Reminder, e.ReminderMinutes);
}

/// <summary>The rules of the timetable, and how the tutor is told about it. Pure and tested.</summary>
public static class ScheduleRules
{
    public const int MaxTitleLength = 80;
    public const int MaxLocationLength = 60;
    public const int MaxEvents = 150;

    /// <summary>How long before an event the reminder may ring: from the start to a day before.</summary>
    public const int MaxReminderMinutes = 1440;

    /// <summary>One-off events stay listed this long after their day.</summary>
    public const int DaysKept = 31;

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>1 = Monday … 7 = Sunday.</summary>
    public static int IsoDay(DateOnly date) => date.DayOfWeek == System.DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;

    /// <summary>Checks and tidies what the student filled in, into <paramref name="target"/>.</summary>
    /// <exception cref="ScheduleException"/>
    public static void Apply(ScheduleEventInput input, ScheduleEvent target, DateOnly today)
    {
        var kind = input.Kind?.Trim().ToLowerInvariant() ?? "";
        if (!ScheduleEventKinds.All.Contains(kind))
            throw new ScheduleException("Choisis le genre d'activité : cours, séance avec Paul ou autre.");

        string? subject = string.IsNullOrWhiteSpace(input.Subject) ? null : input.Subject.Trim();
        if (subject is not null && !SchoolSubjects.All.Contains(subject))
            throw new ScheduleException("Choisis la matière dans la liste.");

        var title = Tidy(input.Title);
        if (title.Length == 0)
            title = subject ?? (kind == ScheduleEventKinds.Paul ? "Séance avec Paul" : "");
        if (title.Length == 0)
            throw new ScheduleException("Donne un nom à l'activité.");
        if (title.Length > MaxTitleLength)
            throw new ScheduleException($"Le nom tient en {MaxTitleLength} caractères.");

        var location = Tidy(input.Location);
        if (location.Length > MaxLocationLength)
            throw new ScheduleException($"Le lieu tient en {MaxLocationLength} caractères.");

        var start = Time(input.Start);
        var end = Time(input.End);
        if (end <= start)
            throw new ScheduleException("L'heure de fin doit venir après l'heure de début.");

        int day;
        DateOnly? date = null;
        if (input.Weekly)
        {
            if (input.DayOfWeek is not (>= 1 and <= 7))
                throw new ScheduleException("Choisis le jour de la semaine.");
            day = input.DayOfWeek.Value;
        }
        else
        {
            if (input.Date is not { } d)
                throw new ScheduleException("Choisis la date.");
            if (d < today.AddDays(-DaysKept) || d > today.AddDays(366))
                throw new ScheduleException("Choisis une date dans l'année qui vient.");
            date = d;
            day = IsoDay(d);
        }

        var minutes = input.ReminderMinutes ?? 15;
        if (minutes is < 0 or > MaxReminderMinutes)
            throw new ScheduleException("Le rappel sonne au plus un jour avant.");

        target.Kind = kind;
        target.Title = title;
        target.Subject = subject;
        target.Location = location.Length == 0 ? null : location;
        target.Weekly = input.Weekly;
        target.DayOfWeek = day;
        target.Date = date;
        target.Start = start;
        target.End = end;
        target.Reminder = input.Reminder;
        target.ReminderMinutes = minutes;
    }

    private static string Tidy(string? text) =>
        string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static TimeOnly Time(string? text) =>
        TimeOnly.TryParseExact(text?.Trim(), ["HH:mm", "H:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
            ? t
            : throw new ScheduleException("Donne les heures sous la forme 08:30.");

    private static string Hour(TimeOnly t) => t.Minute == 0 ? $"{t.Hour} h" : $"{t.Hour} h {t.Minute:00}";

    /// <summary>
    /// For the tutor: his classes at school, day by day, and the sessions planned with him in the next week. Empty when the
    /// timetable is empty.
    /// </summary>
    public static string Describe(IEnumerable<ScheduleEvent> events, DateOnly today)
    {
        var all = events.ToList();
        var lines = new List<string>();

        var school = all.Where(e => e.Weekly && e.Kind == ScheduleEventKinds.School).ToList();
        foreach (var day in school.GroupBy(e => e.DayOfWeek).OrderBy(g => g.Key))
        {
            var name = French.DateTimeFormat.GetDayName((DayOfWeek)(day.Key % 7));
            lines.Add($"- {name} : " + string.Join(", ", day.OrderBy(e => e.Start).Select(e => $"{e.Title} {Hour(e.Start)}–{Hour(e.End)}")));
        }

        var sessions = new List<string>();
        for (var d = today; d <= today.AddDays(6); d = d.AddDays(1))
            foreach (var e in all.Where(e => e.Kind == ScheduleEventKinds.Paul && (e.Weekly ? e.DayOfWeek == IsoDay(d) : e.Date == d))
                         .OrderBy(e => e.Start))
                sessions.Add($"- {d.ToString("dddd d MMMM", French)} à {Hour(e.Start)} : {e.Title}");

        if (lines.Count == 0 && sessions.Count == 0)
            return "";
        var text = "";
        if (lines.Count > 0)
            text += "\n\n**Emploi du temps de l'élève (ses cours chaque semaine) :**\n" + string.Join("\n", lines);
        if (sessions.Count > 0)
            text += "\n\n**Séances avec toi prévues dans son planning :**\n" + string.Join("\n", sessions);
        return text + "\nSers-t'en sans le réciter : pour savoir ce qu'il a vu en classe récemment, et quand il te demande quand " +
               "travailler, propose un créneau libre (par exemple la veille d'un cours ou d'un contrôle).";
    }
}

/// <summary>His timetable: the weekly events, and the one-off ones from a month ago on.</summary>
public sealed record ListScheduleQuery(Guid UserId) : IRequest<IReadOnlyList<ScheduleEventDto>>;

public class ListScheduleQueryHandler(IScheduleRepository schedule) : IRequestHandler<ListScheduleQuery, IReadOnlyList<ScheduleEventDto>>
{
    public async Task<IReadOnlyList<ScheduleEventDto>> Handle(ListScheduleQuery request, CancellationToken ct) =>
        (await schedule.ListAsync(request.UserId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-ScheduleRules.DaysKept), ct))
        .Select(ScheduleEventDto.From).ToList();
}

/// <exception cref="ScheduleException">What he filled in is not accepted.</exception>
public sealed record AddScheduleEventCommand(Guid UserId, ScheduleEventInput Input) : IRequest<ScheduleEventDto>;

public class AddScheduleEventCommandHandler(IScheduleRepository schedule) : IRequestHandler<AddScheduleEventCommand, ScheduleEventDto>
{
    public async Task<ScheduleEventDto> Handle(AddScheduleEventCommand request, CancellationToken ct)
    {
        var e = new ScheduleEvent { UserId = request.UserId, CreatedAt = DateTime.UtcNow };
        // A day of margin: the student's « today » may still be yesterday in UTC.
        ScheduleRules.Apply(request.Input, e, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));
        if (await schedule.CountAsync(request.UserId, ct) >= ScheduleRules.MaxEvents)
            throw new ScheduleException($"Ton emploi du temps a déjà {ScheduleRules.MaxEvents} activités.");
        await schedule.AddAsync(e, ct);
        return ScheduleEventDto.From(e);
    }
}

/// <returns>Null when the event is not his.</returns>
/// <exception cref="ScheduleException">What he filled in is not accepted.</exception>
public sealed record UpdateScheduleEventCommand(Guid UserId, Guid EventId, ScheduleEventInput Input) : IRequest<ScheduleEventDto?>;

public class UpdateScheduleEventCommandHandler(IScheduleRepository schedule) : IRequestHandler<UpdateScheduleEventCommand, ScheduleEventDto?>
{
    public async Task<ScheduleEventDto?> Handle(UpdateScheduleEventCommand request, CancellationToken ct)
    {
        if (await schedule.GetAsync(request.EventId, request.UserId, ct) is not { } e)
            return null;
        ScheduleRules.Apply(request.Input, e, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));
        await schedule.SaveAsync(ct);
        return ScheduleEventDto.From(e);
    }
}

public sealed record DeleteScheduleEventCommand(Guid UserId, Guid EventId) : IRequest<bool>;

public class DeleteScheduleEventCommandHandler(IScheduleRepository schedule) : IRequestHandler<DeleteScheduleEventCommand, bool>
{
    public Task<bool> Handle(DeleteScheduleEventCommand request, CancellationToken ct) => schedule.DeleteAsync(request.EventId, request.UserId, ct);
}
