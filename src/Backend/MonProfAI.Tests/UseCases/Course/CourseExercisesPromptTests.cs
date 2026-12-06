using MonProfAI.Application.UseCases.Course;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.UseCases.Course;

public class CourseExercisesPromptTests
{
    [Fact]
    public void NoExercise_AddsNothing()
    {
        Assert.Equal("", CourseTutorSession.DescribeExercises([]));
    }

    [Fact]
    public void GivenExercises_AreListedWithTheirIdAndState()
    {
        var open = new Exercise
        {
            Id = Guid.NewGuid(),
            Statement = "Donne les coordonnées de $A$\nd'affixe $3-2i$.",
            Status = ExerciseStatus.InProgress,
            Hints = { new ExerciseHint { Level = 1, Content = "rappel" } },
            Attempts = { new ExerciseAttempt { Answer = "(3;2)", IsCorrect = false, Feedback = "" } },
        };
        var done = new Exercise
        {
            Id = Guid.NewGuid(),
            Statement = "Affixe de B(-1;1) ?",
            Status = ExerciseStatus.Solved,
            Result = new ExerciseResult { Succeeded = true },
            Attempts = { new ExerciseAttempt { Answer = "-1+i", IsCorrect = true, Feedback = "" } },
        };

        var text = CourseTutorSession.DescribeExercises([open, done]);

        Assert.Contains($"Exercice 1 (exercice_id : {open.Id}) — en cours", text);
        Assert.Contains("1 réponse(s) enregistrée(s) dont 0 juste(s) ; indices donnés : 1.", text);
        Assert.Contains("Énoncé : Donne les coordonnées de $A$ d'affixe $3-2i$.", text);
        Assert.Contains($"Exercice 2 (exercice_id : {done.Id}) — réussi, terminé", text);
        Assert.Contains("enregistrer_reponse", text);
    }
}
