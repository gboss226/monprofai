using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.CoursePlans;

public class PlanGeneratorTests
{
    private static readonly Guid ArgumentId = Guid.NewGuid();
    private static readonly Guid ModuleId = Guid.NewGuid();
    private static readonly Guid TrigoId = Guid.NewGuid();

    private static PlanRequest Learn(double? argument, double? module, double? trigo, params MethodDifficulty[] difficulties) => new(
        CoursePlanType.Notion,
        new PlanNotion(ArgumentId, "Argument d'un nombre complexe", argument),
        [new PlanNotion(ModuleId, "Module", module), new PlanNotion(TrigoId, "Cosinus et sinus", trigo)],
        difficulties);

    [Fact]
    public void TwoProfiles_SameNotion_GetDifferentPlans()
    {
        var beginner = PlanGenerator.Generate(Learn(argument: 0.2, module: 0.3, trigo: 0.8));
        var confident = PlanGenerator.Generate(Learn(argument: 0.85, module: 0.9, trigo: 0.9));

        Assert.Equal(
            new[] { "diagnostic", "rappel", "cours", "exemple", "exercice_guide", "flashcards" },
            beginner.Steps.Select(s => s.Kind));
        Assert.Equal("Rappel : Module", beginner.Steps[1].Title);
        Assert.Equal("Prérequis fragile : maîtrise à 30 %", beginner.Steps[1].Reason);
        Assert.Equal("Maîtrise à 20 % : on vérifie les bases avant d'avancer", beginner.Steps[0].Reason);

        // Mastered: no diagnostic, no lesson.
        Assert.Equal(new[] { "exercice_guide", "flashcards" }, confident.Steps.Select(s => s.Kind));
        Assert.Contains("on saute le cours", confident.Steps[0].Reason);
    }

    [Fact]
    public void AMiddleLevel_OnlyReviewsTheWeakPoints()
    {
        var plan = PlanGenerator.Generate(Learn(argument: 0.55, module: 0.6, trigo: 0.7));

        Assert.Equal(new[] { "diagnostic", "cours", "exercice_guide", "flashcards" }, plan.Steps.Select(s => s.Kind));
        Assert.Equal("Cours : les points qui coincent", plan.Steps[1].Title);
    }

    [Fact]
    public void RepeatedMethodErrors_AddAReminder_WithTheirReason()
    {
        var errors = new MethodDifficulty(new PlanNotion(TrigoId, "Cosinus et sinus", 0.5), 3);

        var plan = PlanGenerator.Generate(Learn(0.5, 0.6, 0.5, errors));

        var reminder = Assert.Single(plan.Steps, s => s.Kind == "rappel");
        Assert.Equal("Tu as fait 3 erreurs de méthode sur « Cosinus et sinus »", reminder.Reason);
    }

    [Fact]
    public void ANeverWorkedNotion_StartsFromTheKeyIdea()
    {
        var plan = PlanGenerator.Generate(Learn(null, null, null));

        Assert.Equal("Notion jamais travaillée : on regarde ce que tu sais déjà", plan.Steps[0].Reason);
        Assert.Equal("Nouvelle notion : on part de l'idée clé", plan.Steps.Single(s => s.Kind == "cours").Reason);
        Assert.DoesNotContain(plan.Steps, s => s.Kind == "rappel"); // unknown prerequisites are not fragile ones
    }

    [Fact]
    public void AnExercisePlan_FollowsTheResolutionSteps()
    {
        var plan = PlanGenerator.Generate(new PlanRequest(CoursePlanType.Exercise,
            new PlanNotion(ArgumentId, "Argument d'un nombre complexe", 0.3), [], [], ExerciseStatement: "Calculer arg(1+i)."));

        Assert.Equal(
            new[] { "rappel", "comprendre_enonce", "methode", "etapes_guidees", "verification", "exercice_jumeau" },
            plan.Steps.Select(s => s.Kind));
        Assert.Equal("Exercice · Argument d'un nombre complexe", plan.Title);
    }

    [Fact]
    public void Practice_ClimbsFromTheStudentsLevel()
    {
        var weak = PlanGenerator.Generate(new PlanRequest(CoursePlanType.Practice, new PlanNotion(ArgumentId, "Argument", 0.2), [], []));
        var strong = PlanGenerator.Generate(new PlanRequest(CoursePlanType.Practice, new PlanNotion(ArgumentId, "Argument", 0.9), [], []));

        Assert.Equal(new[] { "Exercice 1 · facile", "Exercice 2 · facile", "Exercice 3 · moyen", "Bilan de la série" }, weak.Steps.Select(s => s.Title));
        Assert.Equal("Exercice 1 · moyen", strong.Steps[0].Title);
        Assert.Equal(5, strong.Steps.Count);
    }

    [Fact]
    public void ARevision_TakesTheFragileNotionsOfTheChapter_WeakestFirst()
    {
        var chapter = new[]
        {
            new PlanNotion(Guid.NewGuid(), "Dérivée d'un produit", 0.6),
            new PlanNotion(Guid.NewGuid(), "Dérivées usuelles", 0.9),
            new PlanNotion(Guid.NewGuid(), "Dérivée d'un quotient", 0.2),
            new PlanNotion(Guid.NewGuid(), "Tangente", null),
        };

        var plan = PlanGenerator.Generate(new PlanRequest(CoursePlanType.Revision, null, [], [], "Dérivation", chapter));

        Assert.Equal("Réviser · Dérivation", plan.Title);
        Assert.Equal(
            new[] { "Diagnostic du chapitre", "Reprise : Dérivée d'un quotient", "Reprise : Tangente", "Reprise : Dérivée d'un produit", "Sujet type en conditions réelles" },
            plan.Steps.Select(s => s.Title));
    }
}
