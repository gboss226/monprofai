using Xunit;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Tests.Course;

public class CourseRecapTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Notion Derivatives = new() { Id = Guid.NewGuid(), Title = "Dérivées" };
    private static readonly Notion Limits = new() { Id = Guid.NewGuid(), Title = "Limites" };

    private static Exercise Exercise(Notion notion, double? before, double? after, bool succeeded = true, int minutes = 0,
        params ExerciseAttempt[] attempts)
    {
        var exercise = new Exercise
        {
            Id = Guid.NewGuid(), NotionId = notion.Id, Notion = notion, Statement = "…", CreatedAt = Now.AddMinutes(minutes),
            Attempts = attempts.ToList(),
        };
        if (before is { } b && after is { } a)
            exercise.Result = new ExerciseResult
            {
                Succeeded = succeeded, MasteryBefore = b, MasteryAfter = a, CompletedAt = Now.AddMinutes(minutes + 5),
            };
        return exercise;
    }

    private static NotionMastery Mastery(Notion notion, double score) => new() { NotionId = notion.Id, MasteryScore = score };

    [Fact]
    public void TheSummary_IsSplitFromItsReviewPart()
    {
        Assert.Equal(("Tu as compris la règle.", "le signe de l'argument"),
            CourseRecap.SplitSummary("Tu as compris la règle. À revoir : le signe de l'argument"));
        Assert.Equal(("Bonne séance.", null), CourseRecap.SplitSummary("Bonne séance."));
        Assert.Equal((null, null), CourseRecap.SplitSummary("  "));
    }

    [Fact]
    public void EachNotion_GoesFromItsFirstMasteryToItsLast()
    {
        var exercises = new[]
        {
            Exercise(Derivatives, 0.4, 0.55, minutes: 0),
            Exercise(Limits, 0.2, 0.3, minutes: 10),
            Exercise(Derivatives, 0.55, 0.75, minutes: 20),
        };

        var notions = CourseRecap.Notions(exercises, Derivatives.Id, "Dérivées", new Dictionary<Guid, NotionMastery>());

        Assert.Equal(new[] { "Dérivées", "Limites" }, notions.Select(n => n.Title));
        Assert.Equal((0.4, 0.75, 2, 2), (notions[0].MasteryBefore!.Value, notions[0].MasteryAfter!.Value, notions[0].Exercises, notions[0].Succeeded));
        Assert.Equal((0.2, 0.3), (notions[1].MasteryBefore!.Value, notions[1].MasteryAfter!.Value));
    }

    [Fact]
    public void ACourseWithoutExercise_StillShowsItsNotion_WithItsCurrentMastery()
    {
        var current = new Dictionary<Guid, NotionMastery> { [Derivatives.Id] = Mastery(Derivatives, 0.6) };

        var notion = Assert.Single(CourseRecap.Notions(Array.Empty<Exercise>(), Derivatives.Id, "Dérivées", current));

        Assert.Equal((0.6, 0.6, 0), (notion.MasteryBefore!.Value, notion.MasteryAfter!.Value, notion.Exercises));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(0.2, 1)]
    [InlineData(0.5, 3)]
    [InlineData(0.8, 7)]
    public void TheReviewComes_SoonerWhenTheNotionIsFragile(double? mastery, int days) =>
        Assert.Equal(days, CourseRecap.DaysBeforeReview(mastery));

    [Fact]
    public void TheNextReview_IsTheSoonestNotion_OrAnEarlierFlashcard()
    {
        var notions = CourseRecap.Notions(
            new[] { Exercise(Derivatives, 0.4, 0.8), Exercise(Limits, 0.3, 0.5, minutes: 10) },
            null, null, new Dictionary<Guid, NotionMastery>());

        var byMastery = CourseRecap.NextReview(notions, Array.Empty<Flashcard>(), Now)!.Value;
        Assert.Equal(("Limites", Now.Date.AddDays(3)), (byMastery.Notion.Title, byMastery.At));

        var card = new Flashcard { NotionId = Derivatives.Id, DueAt = Now.AddDays(1) };
        var byCard = CourseRecap.NextReview(notions, new[] { card }, Now)!.Value;
        Assert.Equal(("Dérivées", Now.AddDays(1)), (byCard.Notion.Title, byCard.At));

        var late = new Flashcard { NotionId = Derivatives.Id, DueAt = Now.AddDays(-2) };
        Assert.Equal(Now, CourseRecap.NextReview(notions, new[] { late }, Now)!.Value.At); // never in the past
    }

    [Fact]
    public void WhatToReview_IsTheTutorsNote_ThenTheMethodErrors()
    {
        var methodError = new ExerciseAttempt { ErrorKind = AttemptErrorKind.Method, DifficultyNotion = Limits };
        var calculation = new ExerciseAttempt { ErrorKind = AttemptErrorKind.Calculation };
        var exercises = new[] { Exercise(Derivatives, 0.4, 0.5, false, 0, methodError, calculation) };

        var recap = CourseRecap.Build("Bien travaillé. À revoir : le −1 de l'exposant", exercises, Derivatives.Id, "Dérivées",
            new Dictionary<Guid, NotionMastery>(), Array.Empty<Flashcard>(), Now);

        Assert.Equal("Bien travaillé.", recap.Summary);
        Assert.Equal(new[] { "le −1 de l'exposant", "Méthode : Limites" }, recap.ToReview);
        Assert.Equal(Now.Date.AddDays(3), recap.NextReviewAt);
        Assert.Equal("Dérivées", recap.NextReviewNotionTitle);
    }
}
