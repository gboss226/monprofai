using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.CoursePlans;

public class CoursePlanRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);

    private static CoursePlan Plan() => CoursePlanRules.Create(
        new GeneratedPlan(CoursePlanType.Notion, "Argument", new PlannedStep[]
        {
            new("diagnostic", "Mini-diagnostic", null, "r1"),
            new("cours", "Cours", null, "r2"),
            new("exercice_guide", "Exercices", null, "r3"),
        }), Guid.NewGuid(), Guid.NewGuid(), null, null, Now);

    private static string States(CoursePlan plan) =>
        string.Join(" ", CoursePlanRules.Ordered(plan).Select(s => $"{s.Key}:{PlanStepKinds.StatusName(s.Status)}"));

    [Fact]
    public void ANewPlan_StartsWithItsFirstStep()
    {
        Assert.Equal("e1:en_cours e2:a_faire e3:a_faire", States(Plan()));
    }

    [Fact]
    public void FinishingOrSkippingTheCurrentStep_StartsTheNext_ThenThePlanIsDone()
    {
        var plan = Plan();
        CoursePlanRules.Complete(plan, "e1", "acquis", Now);
        Assert.Equal("e1:faite e2:en_cours e3:a_faire", States(plan));

        CoursePlanRules.Skip(plan, "e2", "réussi facilement", Now);
        CoursePlanRules.Complete(plan, "e3", null, Now);
        Assert.Equal("e1:faite e2:sautee e3:faite", States(plan));
        Assert.Equal(CoursePlanStatus.Done, plan.Status);
    }

    [Fact]
    public void AStepAddedBeforeTheCurrentOne_IsDoneFirst()
    {
        var plan = Plan();
        CoursePlanRules.Complete(plan, "e1", null, Now);

        var reminder = CoursePlanRules.AddStep(plan, 2, "rappel", "Rappel : le module", null, "Tu bloques sur le module", Now);

        Assert.Equal("e4", reminder.Key);
        Assert.True(reminder.AddedDuringSession);
        Assert.Equal("e1:faite e4:en_cours e2:a_faire e3:a_faire", States(plan));
    }

    [Fact]
    public void AStepAddedWithoutPosition_ComesRightAfterTheCurrentOne()
    {
        var plan = Plan();
        CoursePlanRules.AddStep(plan, null, "exemple", "Un autre exemple", null, "Pour être sûr", Now);
        Assert.Equal("e1:en_cours e4:a_faire e2:a_faire e3:a_faire", States(plan));
    }

    [Fact]
    public void GoingBack_MakesAnEarlierStepCurrent()
    {
        var plan = Plan();
        CoursePlanRules.Complete(plan, "e1", null, Now);
        CoursePlanRules.GoTo(plan, "e1", Now);
        Assert.Equal("e1:en_cours e2:a_faire e3:a_faire", States(plan));
    }

    [Fact]
    public void WrongChanges_AreRefused_WithAMessage()
    {
        var plan = Plan();
        Assert.Contains("n'existe pas", Assert.Throws<PlanRuleException>(() => CoursePlanRules.Skip(plan, "e9", null, Now)).Message);
        CoursePlanRules.Complete(plan, "e1", null, Now);
        Assert.Contains("déjà faite", Assert.Throws<PlanRuleException>(() => CoursePlanRules.Skip(plan, "e1", null, Now)).Message);
        Assert.Contains("n'existe pas", Assert.Throws<PlanRuleException>(() => CoursePlanRules.AddStep(plan, 1, "danse", "x", null, "y", Now)).Message);
    }

    [Fact]
    public void TheEvent_CarriesTheWholePlan_WithFrenchKeys()
    {
        var json = CoursePlanRules.Event(Plan(), "cree").ToJsonString();
        Assert.Contains("\"type\":\"plan\"", json);
        Assert.Contains("\"changement\":\"cree\"", json);
        Assert.Contains("\"etapes\":[{\"id\":\"e1\",\"type\":\"diagnostic\"", json);
        Assert.Contains("\"statut\":\"en_cours\"", json);
    }
}
