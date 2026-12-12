using System.Globalization;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Planning;

/// <summary>A test the student cannot add, with the reason he is shown.</summary>
public sealed class SchoolTestException(string message) : Exception(message);

public sealed record SchoolTestDto(Guid Id, DateOnly Date, string Subject, string Topic)
{
    public static SchoolTestDto From(SchoolTest t) => new(t.Id, t.Date, t.Subject, t.Topic);
}

/// <summary>The rules of the tests of the planning, and how the tutor is told about them. Pure and tested.</summary>
public static class SchoolTestRules
{
    public const int MaxTopicLength = 120;
    public const int MaxDaysAhead = 366;

    /// <summary>How far ahead the tutor is told about tests.</summary>
    public const int DaysTold = 21;

    /// <summary>Past tests stay listed this long (the student may want to see what he had).</summary>
    public const int DaysKept = 7;

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <exception cref="SchoolTestException"/>
    public static (string Subject, string Topic) Check(DateOnly date, string? subject, string? topic, DateOnly today)
    {
        if (date < today || date > today.AddDays(MaxDaysAhead))
            throw new SchoolTestException("Choisis une date entre aujourd'hui et dans un an.");
        var s = subject?.Trim() ?? "";
        if (!SchoolSubjects.All.Contains(s))
            throw new SchoolTestException("Choisis la matière dans la liste.");
        var t = string.Join(' ', (topic ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (t.Length == 0)
            throw new SchoolTestException("Dis sur quoi porte le contrôle (par exemple « les fractions »).");
        if (t.Length > MaxTopicLength)
            throw new SchoolTestException($"Le sujet du contrôle tient en {MaxTopicLength} caractères.");
        return (s, t);
    }

    /// <summary>« dans 3 jours », « demain », « aujourd'hui ».</summary>
    public static string When(DateOnly date, DateOnly today) => (date.DayNumber - today.DayNumber) switch
    {
        0 => "aujourd'hui",
        1 => "demain",
        var d => $"dans {d} jours",
    };

    /// <summary>For the tutor: the student's tests in the next <see cref="DaysTold"/> days.</summary>
    public static string Describe(IEnumerable<SchoolTest> tests, DateOnly today)
    {
        var soon = tests.Where(t => t.Date >= today && t.Date <= today.AddDays(DaysTold)).OrderBy(t => t.Date).ToList();
        if (soon.Count == 0)
            return "";
        var lines = soon.Select(t => $"- {t.Date.ToString("dddd d MMMM", French)} ({When(t.Date, today)}) : {t.Subject}, « {t.Topic} »");
        return "\n\n**Contrôles notés par l'élève dans son planning :**\n" + string.Join("\n", lines) +
               "\nTiens-en compte : quand il ne sait pas quoi faire, propose de réviser le plus proche (creer_plan, intention revision, " +
               "avec sa date dans « echeance ») ; dans un plan, donne la priorité à ce qui tombe au contrôle.";
    }
}

/// <summary>His tests from a week ago on, soonest first.</summary>
public sealed record ListSchoolTestsQuery(Guid UserId) : IRequest<IReadOnlyList<SchoolTestDto>>;

public class ListSchoolTestsQueryHandler(ISchoolTestRepository tests) : IRequestHandler<ListSchoolTestsQuery, IReadOnlyList<SchoolTestDto>>
{
    public async Task<IReadOnlyList<SchoolTestDto>> Handle(ListSchoolTestsQuery request, CancellationToken ct) =>
        (await tests.ListAsync(request.UserId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-SchoolTestRules.DaysKept), ct))
        .Select(SchoolTestDto.From).ToList();
}

/// <exception cref="SchoolTestException">Date, subject or topic not accepted.</exception>
public sealed record AddSchoolTestCommand(Guid UserId, DateOnly Date, string? Subject, string? Topic) : IRequest<SchoolTestDto>;

public class AddSchoolTestCommandHandler(ISchoolTestRepository tests) : IRequestHandler<AddSchoolTestCommand, SchoolTestDto>
{
    public const int MaxUpcoming = 30;

    public async Task<SchoolTestDto> Handle(AddSchoolTestCommand request, CancellationToken ct)
    {
        // A day of margin: the student's « today » may still be yesterday in UTC.
        var today = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var (subject, topic) = SchoolTestRules.Check(request.Date, request.Subject, request.Topic, today);
        if ((await tests.ListAsync(request.UserId, today, ct)).Count >= MaxUpcoming)
            throw new SchoolTestException($"Tu as déjà {MaxUpcoming} contrôles à venir dans ton planning.");
        var test = new SchoolTest { UserId = request.UserId, Date = request.Date, Subject = subject, Topic = topic, CreatedAt = DateTime.UtcNow };
        await tests.AddAsync(test, ct);
        return SchoolTestDto.From(test);
    }
}

public sealed record DeleteSchoolTestCommand(Guid UserId, Guid TestId) : IRequest<bool>;

public class DeleteSchoolTestCommandHandler(ISchoolTestRepository tests) : IRequestHandler<DeleteSchoolTestCommand, bool>
{
    public Task<bool> Handle(DeleteSchoolTestCommand request, CancellationToken ct) => tests.DeleteAsync(request.TestId, request.UserId, ct);
}
