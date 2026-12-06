using System.Globalization;
using System.Text.RegularExpressions;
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

    /// <summary>The words that make a class a test: « Contrôle de maths », « DS », « interro », « bac blanc »…</summary>
    private static readonly Regex TestWords = new(
        @"\b(contr[ôo]les?|ds|dst|devoirs? surveill[ée]s?|interros?|interrogations?|[ée]valuations?|examens?|bac blanc|brevet blanc|partiels?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>A class at school, on one day, whose name says it is a test (« Contrôle de maths »).</summary>
    public static bool IsTest(ScheduleEvent e) =>
        e.Kind == ScheduleEventKinds.School && !e.Weekly && e.Date is not null && TestWords.IsMatch(e.Title);

    /// <summary>The tests of the timetable from <paramref name="today"/> on, soonest first.</summary>
    public static IReadOnlyList<ScheduleEvent> Tests(IEnumerable<ScheduleEvent> events, DateOnly today) =>
        events.Where(e => IsTest(e) && e.Date >= today).OrderBy(e => e.Date).ThenBy(e => e.Start).ToList();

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

        var tests = Tests(all, today).Where(e => e.Date <= today.AddDays(SchoolTestRules.DaysTold))
            .Select(e => $"- {e.Date!.Value.ToString("dddd d MMMM", French)} ({SchoolTestRules.When(e.Date.Value, today)}) à {Hour(e.Start)} : {e.Title}" +
                         (e.Subject is not null && !e.Title.Contains(e.Subject, StringComparison.OrdinalIgnoreCase) ? $" ({e.Subject})" : ""))
            .ToList();

        if (lines.Count == 0 && sessions.Count == 0 && tests.Count == 0)
            return "";
        var text = "";
        if (tests.Count > 0)
            text += "\n\n**Contrôles dans son emploi du temps :**\n" + string.Join("\n", tests) +
                    "\nTiens-en compte : quand il ne sait pas quoi faire, propose de réviser le plus proche (creer_plan, intention revision, " +
                    "avec sa date dans « echeance ») ; dans un plan, donne la priorité à ce qui tombe au contrôle.";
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

/// <summary>What an import did: added, already there, refused (with the first reasons).</summary>
public sealed record ScheduleImportResult(int Imported, int Duplicates, int Refused, IReadOnlyList<string> Reasons);

/// <summary>
/// Imports a timetable (read from a calendar file by the page): each event is checked like one added by hand, the ones
/// already in the timetable are skipped. With <see cref="ReplaceSchool"/>, his classes at school are deleted first.
/// </summary>
public sealed record ImportScheduleCommand(Guid UserId, IReadOnlyList<ScheduleEventInput> Events, bool ReplaceSchool) : IRequest<ScheduleImportResult>;

public class ImportScheduleCommandHandler(IScheduleRepository schedule) : IRequestHandler<ImportScheduleCommand, ScheduleImportResult>
{
    public const int MaxPerImport = ScheduleRules.MaxEvents;

    public async Task<ScheduleImportResult> Handle(ImportScheduleCommand request, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        if (request.ReplaceSchool)
            await schedule.DeleteKindAsync(request.UserId, ScheduleEventKinds.School, ct);

        var existing = await schedule.ListAsync(request.UserId, today.AddDays(-ScheduleRules.DaysKept), ct);
        var keys = existing.Select(Key).ToHashSet();
        var room = ScheduleRules.MaxEvents - await schedule.CountAsync(request.UserId, ct);

        var added = new List<ScheduleEvent>();
        int duplicates = 0, refused = 0;
        var reasons = new List<string>();
        foreach (var input in request.Events.Take(MaxPerImport))
        {
            var e = new ScheduleEvent { UserId = request.UserId, CreatedAt = DateTime.UtcNow };
            try
            {
                ScheduleRules.Apply(input, e, today);
            }
            catch (ScheduleException ex)
            {
                refused++;
                if (reasons.Count < 5)
                    reasons.Add($"{input.Title?.Trim()} : {ex.Message}");
                continue;
            }
            if (!keys.Add(Key(e)))
            {
                duplicates++;
                continue;
            }
            if (added.Count >= room)
            {
                refused++;
                if (reasons.Count < 5)
                    reasons.Add($"Ton emploi du temps est plein ({ScheduleRules.MaxEvents} activités).");
                continue;
            }
            added.Add(e);
        }
        refused += Math.Max(0, request.Events.Count - MaxPerImport);
        await schedule.AddRangeAsync(added, ct);
        return new ScheduleImportResult(added.Count, duplicates, refused, reasons);
    }

    private static string Key(ScheduleEvent e) =>
        $"{e.Kind}|{e.Title.ToLowerInvariant()}|{e.Weekly}|{e.DayOfWeek}|{e.Date}|{e.Start}|{e.End}";
}
