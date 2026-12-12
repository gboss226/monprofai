using MonProfAI.Application.UseCases.Home;
using Xunit;

namespace MonProfAI.Tests.Home;

public class HomeRulesTests
{
    private static readonly DateOnly Monday = new(2026, 11, 30);

    private static DateTime At(int hour, int minute) => new(2026, 11, 30, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void StudyTime_CountsTheGapsOfOneSession_NotThePauses()
    {
        // Monday: 10:00, 10:04, 10:09 (one session: 9 min + 1 for the last), then 15:00 alone (1 min).
        var times = new[] { At(10, 0), At(10, 4), At(10, 9), At(15, 0), new DateTime(2026, 12, 2, 18, 0, 0, DateTimeKind.Utc) };

        var minutes = HomeRules.MinutesPerDay(times, 0, Monday);

        Assert.Equal(new[] { 11, 0, 1, 0, 0, 0, 0 }, minutes);
    }

    [Fact]
    public void StudyTime_UsesTheStudentsDay()
    {
        // 23:30 UTC on Monday is Tuesday 00:30 in Paris (offset −60).
        var minutes = HomeRules.MinutesPerDay(new[] { new DateTime(2026, 11, 30, 23, 30, 0, DateTimeKind.Utc) }, -60, Monday);
        Assert.Equal(1, minutes[1]);
    }

    [Theory]
    [InlineData(80, "1 h 20")]
    [InlineData(60, "1 h")]
    [InlineData(45, "45 min")]
    public void Durations_ReadLikeTheMockup(int minutes, string text) => Assert.Equal(text, HomeRules.Duration(minutes));

    [Fact]
    public void AChapter_IsNotStarted_UntilOneNotionIsWorked()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.Null(HomeRules.ChapterMastery([a, b], new Dictionary<Guid, double>()));
        Assert.Equal(0.4, HomeRules.ChapterMastery([a, b], new Dictionary<Guid, double> { [a] = 0.8 })!.Value, precision: 6);
    }

    [Fact]
    public void TheLastQuestion_KeepsItsFormulaWhole()
    {
        Assert.Equal("Tu peux calculer $(x^3)'$ maintenant ?",
            HomeRules.LastQuestion("Bravo, c'est juste. On a vu que $(x^5)' = 5x^4$. Tu peux calculer $(x^3)'$ maintenant ?"));
        Assert.Null(HomeRules.LastQuestion("Très bien, on s'arrête là."));
    }

    [Fact]
    public void TheLastFormulas_FollowTheBoard_ErasingIncluded()
    {
        var boards = new[]
        {
            """[{"type":"formule","latex":"a"},{"type":"formule","latex":"b"}]""",
            null,
            """[{"type":"effacer","cible":"tout"},{"type":"formule","latex":"(x^n)' = n x^{n-1}"},{"type":"point","nom":"A","x":1,"y":2}]""",
            """[{"type":"formule","latex":"(x^5)' = 5x^4"}]""",
            "pas du json",
        };

        Assert.Equal(new[] { "(x^n)' = n x^{n-1}", "(x^5)' = 5x^4" }, HomeRules.LastFormulas(boards));
    }

    [Fact]
    public void AnExerciseLabel_IsItsFirstLine_WithoutCuttingAFormula()
    {
        Assert.Equal("Exercice 47 p. 112", HomeRules.ExerciseLabel("Exercice 47 p. 112\nSoit f(x) = x^2."));
        Assert.Equal("Calculer la dérivée de…", HomeRules.ExerciseLabel("Calculer la dérivée de $f(x) = \\frac{3x^2 + 2x - 1}{x^2 + 1}$ sur R", 30));
    }

    [Fact]
    public void ASession_LastsItsActiveMinutes() =>
        Assert.Equal(11, HomeRules.SessionMinutes(new[] { At(10, 9), At(10, 0), At(10, 4), At(15, 0) }));

    [Fact]
    public void ATest_IsToldToPaul_OnlyWhenItIsSoon()
    {
        var today = new DateOnly(2026, 12, 7);
        var tests = new[]
        {
            new MonProfAI.Domain.Entities.SchoolTest { Date = today.AddDays(1), Subject = "Français", Topic = "le conte" },
            new MonProfAI.Domain.Entities.SchoolTest { Date = today.AddDays(40), Subject = "Anglais", Topic = "prétérit" },
        };
        var text = MonProfAI.Application.UseCases.Planning.SchoolTestRules.Describe(tests, today);
        Assert.Contains("mardi 8 décembre (demain) : Français, « le conte »", text);
        Assert.DoesNotContain("prétérit", text);
        Assert.Equal("", MonProfAI.Application.UseCases.Planning.SchoolTestRules.Describe([], today));
    }

    [Fact]
    public void TheTimetable_IsToldToPaul_DayByDay()
    {
        var monday = new DateOnly(2026, 12, 7);
        var events = new[]
        {
            new MonProfAI.Domain.Entities.ScheduleEvent { Kind = "cours", Title = "Français", Weekly = true, DayOfWeek = 1, Start = new TimeOnly(9, 0), End = new TimeOnly(10, 0) },
            new MonProfAI.Domain.Entities.ScheduleEvent { Kind = "cours", Title = "Maths", Weekly = true, DayOfWeek = 1, Start = new TimeOnly(8, 0), End = new TimeOnly(9, 0) },
            new MonProfAI.Domain.Entities.ScheduleEvent { Kind = "paul", Title = "Fractions", Weekly = true, DayOfWeek = 3, Start = new TimeOnly(17, 30), End = new TimeOnly(18, 0) },
            new MonProfAI.Domain.Entities.ScheduleEvent { Kind = "autre", Title = "Judo", Weekly = true, DayOfWeek = 2, Start = new TimeOnly(18, 0), End = new TimeOnly(19, 0) },
        };
        var text = MonProfAI.Application.UseCases.Planning.ScheduleRules.Describe(events, monday);
        Assert.Contains("- lundi : Maths 8 h–9 h, Français 9 h–10 h", text);
        Assert.Contains("- mercredi 9 décembre à 17 h 30 : Fractions", text);
        Assert.DoesNotContain("Judo", text);
        Assert.Equal("", MonProfAI.Application.UseCases.Planning.ScheduleRules.Describe([], monday));
    }

    [Fact]
    public void AOneOffEvent_TakesTheDayOfItsDate()
    {
        var e = new MonProfAI.Domain.Entities.ScheduleEvent();
        MonProfAI.Application.UseCases.Planning.ScheduleRules.Apply(
            new("autre", "Dentiste", null, null, false, null, new DateOnly(2026, 12, 13), "14:00", "14:30", true, null),
            e, new DateOnly(2026, 12, 5));
        Assert.Equal(7, e.DayOfWeek);
        Assert.Equal(15, e.ReminderMinutes);
    }

    private static DateTime Day(int month, int day, int hour = 18) => new(2026, month, day, hour, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Streak_GoesOnPastMonday()
    {
        // Friday 27 Nov to Wednesday 2 Dec, every day: the series does not start again on Monday 30.
        var times = Enumerable.Range(27, 4).Select(d => Day(11, d)).Concat(new[] { Day(12, 1), Day(12, 2) });

        Assert.Equal(6, HomeRules.Streak(times, 0, new DateOnly(2026, 12, 2)));
    }

    [Fact]
    public void Streak_IsKeptUntilTheEndOfTheDay()
    {
        // Nothing yet today (Thursday 3): the series ending yesterday still counts.
        var times = new[] { Day(12, 1), Day(12, 2) };

        Assert.Equal(2, HomeRules.Streak(times, 0, new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void Streak_StopsAtADayWithoutWork()
    {
        // A hole on Tuesday 1: only Wednesday 2 and today count.
        var times = new[] { Day(11, 29), Day(11, 30), Day(12, 2), Day(12, 3, 9) };

        Assert.Equal(2, HomeRules.Streak(times, 0, new DateOnly(2026, 12, 3)));
        Assert.Equal(0, HomeRules.Streak(times, 0, new DateOnly(2026, 12, 5)));
    }

    [Fact]
    public void Streak_FollowsTheLocalDay()
    {
        // 23:30 UTC on 1 Dec is 0:30 on 2 Dec in Paris (offset -60): with 2 Dec, two days in a row.
        var times = new[] { Day(12, 1, 23).AddMinutes(30), Day(12, 3, 10) };

        Assert.Equal(2, HomeRules.Streak(times, -60, new DateOnly(2026, 12, 3)));
        Assert.Equal(1, HomeRules.Streak(times, 0, new DateOnly(2026, 12, 3)));
    }
}
