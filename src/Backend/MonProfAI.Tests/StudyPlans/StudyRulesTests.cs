using System.Text.Json;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Flashcards;
using MonProfAI.Application.UseCases.StudyPlans;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.StudyPlans;

public class StudyRulesTests
{
    [Theory]
    [InlineData(null, DiagnosticOutcome.Right, 0.55)]
    [InlineData(null, DiagnosticOutcome.Wrong, 0.25)]
    [InlineData(null, DiagnosticOutcome.DontKnow, 0.1)]
    [InlineData(0.2, DiagnosticOutcome.Right, 0.4)]
    [InlineData(0.9, DiagnosticOutcome.Right, 0.9)]
    [InlineData(0.5, DiagnosticOutcome.Wrong, 0.4)]
    public void DiagnosticRule_MovesMastery(double? previous, DiagnosticOutcome outcome, double expected) =>
        Assert.Equal(expected, DiagnosticRule.Apply(previous, outcome), precision: 6);

    [Fact]
    public void Leitner_KnownGoesUp_ForgottenGoesBackToOne()
    {
        var now = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal((2, now.AddDays(1)), FlashcardRules.Review(1, known: true, now));
        Assert.Equal((5, now.AddDays(14)), FlashcardRules.Review(5, known: true, now));
        Assert.Equal((1, now), FlashcardRules.Review(4, known: false, now));
    }

    [Fact]
    public void PlanSessions_AreDone_WhenMasteryGrowsEnough()
    {
        Assert.False(StudyPlanBuilder.IsDone(0.2, null, 1, 2));
        Assert.False(StudyPlanBuilder.IsDone(0.2, 0.2, 1, 2));
        Assert.True(StudyPlanBuilder.IsDone(0.2, 0.42, 1, 2));        // 0.2 + 0.55 × 0.7 / 2 ≈ 0.39
        Assert.False(StudyPlanBuilder.IsDone(0.2, 0.42, 2, 2));
        Assert.True(StudyPlanBuilder.IsDone(0.6, 0.8, 1, 1));         // mastered
        Assert.True(StudyPlanBuilder.IsDone(null, 0.55, 1, 1));       // new notion: 0.525 needed
    }

    [Fact]
    public void ThePlan_StopsAtItsCapacity_AndSkipsMasteredNotions()
    {
        var chapter = new Chapter { Id = Guid.NewGuid(), Title = "C", Order = 1, SchoolLevel = SchoolLevel.Seconde };
        var notions = Enumerable.Range(1, 10).Select(i => new Notion { Id = Guid.NewGuid(), Title = $"N{i}", Order = i, Chapter = chapter }).ToList();
        var mastery = new Dictionary<Guid, double> { [notions[0].Id] = 0.9, [notions[1].Id] = 0.1 };

        var plan = StudyPlanBuilder.Build(notions, notions, mastery, sessionsPerWeek: 1, maxWeeks: 4);

        Assert.Equal(new[] { "N2", "N2", "N3", "N4" }, plan.Select(p => p.Notion.Title));
        Assert.Equal(new[] { 1, 2, 3, 4 }, plan.Select(p => p.Week));
        Assert.DoesNotContain(plan, p => p.Notion.Title == "N1");
    }

    [Fact]
    public void TheDiagnostic_TakesOneNotionPerChapterInTurn_UnworkedFirst()
    {
        var a = new Chapter { Id = Guid.NewGuid(), Title = "A", Order = 1 };
        var b = new Chapter { Id = Guid.NewGuid(), Title = "B", Order = 2 };
        var a1 = new Notion { Id = Guid.NewGuid(), Title = "A1", Order = 1, Chapter = a };
        var a2 = new Notion { Id = Guid.NewGuid(), Title = "A2", Order = 2, Chapter = a };
        var b1 = new Notion { Id = Guid.NewGuid(), Title = "B1", Order = 1, Chapter = b };

        var picked = StartDiagnosticCommandHandler.PickNotions(new[] { a1, a2, b1 }, new Dictionary<Guid, double> { [a1.Id] = 0.9 }, 3);

        Assert.Equal(new[] { "A2", "B1", "A1" }, picked.Select(n => n.Title));
    }

    [Fact]
    public void DiagnosticQuestions_KeepTheRightAnswer_AfterTheShuffle()
    {
        var notion = new Notion { Id = Guid.NewGuid(), Title = "N", Chapter = new Chapter { Title = "C" } };
        using var doc = JsonDocument.Parse("""
            [{"code":"Q1","question":"2+2 ?","choix":["3","4","5","6"],"bonne":1,"explication":"."},
             {"code":"Q1","question":"doublon","choix":["a","b","c","d"],"bonne":0},
             {"code":"Q2","question":"hors liste","choix":["a","b","c","d"],"bonne":0}]
            """);

        var parsed = StartDiagnosticCommandHandler.Parse(doc.RootElement, new[] { notion }, new Random(3));

        var q = Assert.Single(parsed);
        Assert.Equal("4", q.Choices[q.Correct]);
    }

    [Fact]
    public void Memory_SaysWhatBlocked_AndAsksToGoBackToIt()
    {
        var argument = new Notion { Title = "Argument" };
        var exercise = new Exercise { Statement = "Calcule arg(1+i)." };
        exercise.Attempts.Add(new ExerciseAttempt { ErrorKind = AttemptErrorKind.Method, DifficultyNotion = argument });
        exercise.Attempts.Add(new ExerciseAttempt { ErrorKind = AttemptErrorKind.Calculation });
        var now = new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);
        var course = new PastCourse(new Conversation { Notion = new Notion { Title = "Forme trigonométrique" }, UpdatedAt = now.AddDays(-2) }, new[] { exercise });

        var memory = CourseMemory.Describe(new[] { course }, null, now);

        Assert.Contains("il y a 2 jours — « Forme trigonométrique » : 1 exercice(s), 0 réussi(s), 1 erreur(s) de calcul ; il bloquait sur « Argument »", memory);
        Assert.Contains("exercice non terminé : Calcule arg(1+i).", memory);
        Assert.Contains("on reprend 5 minutes avant d'avancer", memory);
        Assert.Equal("", CourseMemory.Describe(Array.Empty<PastCourse>(), null, now));
    }
}
