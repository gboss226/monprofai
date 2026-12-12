using MonProfAI.Application.UseCases.CourseDocuments;
using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.StudentChapters;

public class CourseSupportRulesTests
{
    private static CourseDocument Doc(string name) => new() { FileName = name, Kind = "texte", Text = "…" };

    [Fact]
    public void WithoutAnySupport_PaulAsksForIt_BeforeThePlan()
    {
        var text = CourseDocumentRules.DescribeLibrary([], asked: false);
        Assert.Contains("appelle demander_support", text);
        Assert.Contains("AVANT de créer le plan", text);
        Assert.Contains("construis le cours toi-même", text);
        Assert.DoesNotContain("utiliser_supports", text);
    }

    [Fact]
    public void WithFiledSupports_PaulFirstLooksForTheMatchingChapter()
    {
        var id = Guid.NewGuid();
        var text = CourseDocumentRules.DescribeLibrary(
            [new FiledChapter(id, true, "Histoire-Géographie", "La Révolution", [Doc("cours.pdf"), Doc("photo.jpg")])], asked: false);
        Assert.Contains($"[chapitre_id {id}] Histoire-Géographie · « La Révolution » (chapitre noté par l'élève) : cours.pdf, photo.jpg", text);
        Assert.Contains("appelle utiliser_supports", text);
        Assert.Contains("sinon, appelle demander_support", text);
    }

    [Fact]
    public void OnceAsked_PaulDoesNotAskAgain()
    {
        var text = CourseDocumentRules.DescribeLibrary([], asked: true);
        Assert.Contains("ne le redemande pas", text);
        Assert.DoesNotContain("appelle demander_support", text);
    }

    [Fact]
    public void ACourseOutsideTheProgramme_GetsAPlanFromItsTopic()
    {
        var plan = PlanGenerator.Generate(new PlanRequest(CoursePlanType.Notion, null, [], [], Topic: "La Révolution française"));
        Assert.Equal("La Révolution française", plan.Title);
        Assert.Equal(new[] { "diagnostic", "cours", "exemple", "exercice_guide", "bilan" }, plan.Steps.Select(s => s.Kind));
        Assert.All(plan.Steps, s => Assert.Null(s.NotionId));
        Assert.Contains("ton professeur", plan.Steps[1].Reason);

        var revision = PlanGenerator.Generate(new PlanRequest(CoursePlanType.Revision, null, [], [], Topic: "La Révolution française"));
        Assert.Equal("Réviser · La Révolution française", revision.Title);
    }
}
