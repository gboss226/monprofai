using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.KnowledgeGraph;
using MonProfAI.Application.UseCases.LevelChecks;
using MonProfAI.Application.UseCases.StudyPlans;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Seeding;
using Xunit;

namespace MonProfAI.Tests.KnowledgeGraph;

/// <summary>Going up the prerequisites, from a notion the student fails to the gap behind it.</summary>
public class GapFinderTests
{
    private static readonly Subject Maths = new() { Code = "maths", Name = "Mathématiques" };
    private static readonly Chapter Quatrieme = new() { Id = Guid.NewGuid(), Title = "Calcul littéral", Subject = Maths, SchoolLevel = SchoolLevel.Quatrieme, Order = 1 };
    private static readonly Chapter Troisieme = new() { Id = Guid.NewGuid(), Title = "Calcul littéral", Subject = Maths, SchoolLevel = SchoolLevel.Troisieme, Order = 1 };
    private static readonly Chapter Seconde = new() { Id = Guid.NewGuid(), Title = "Fonctions", Subject = Maths, SchoolLevel = SchoolLevel.Seconde, Order = 1 };

    private static Notion N(string title, Chapter chapter, int order, params Notion[] prerequisites)
    {
        var notion = new Notion { Id = Guid.NewGuid(), Title = title, Chapter = chapter, Order = order };
        foreach (var p in prerequisites)
            notion.Prerequisites.Add(new NotionPrerequisite { NotionId = notion.Id, PrerequisiteNotionId = p.Id });
        return notion;
    }

    private static readonly Notion Developper = N("Développer", Quatrieme, 1);
    private static readonly Notion Factoriser = N("Factoriser", Troisieme, 1, Developper);
    private static readonly Notion Image = N("Image", Troisieme, 2);
    private static readonly Notion Carre = N("Fonction carré", Seconde, 1, Factoriser, Image);
    private static readonly Notion Signe = N("Tableau de signes", Seconde, 2, Carre);
    private static readonly IReadOnlyDictionary<Guid, Notion> All =
        new[] { Developper, Factoriser, Image, Carre, Signe }.ToDictionary(n => n.Id);

    private static Dictionary<Guid, double> Scores(params (Notion Notion, double Score)[] scores) =>
        scores.ToDictionary(s => s.Notion.Id, s => s.Score);

    [Fact]
    public void A2ndeStudentStuckOnFunctions_IsSentBackToThe3emeCalculLitteral()
    {
        var gap = GapFinder.Find(Carre, All, Scores((Carre, 0.2), (Image, 0.9), (Factoriser, 0.2), (Developper, 0.8)));

        Assert.Equal(Factoriser, gap!.Root);
        Assert.Equal(new[] { Factoriser, Carre }, gap.Path);
    }

    [Fact]
    public void TheOrigin_IsTheFragileNotionWithNoneUnderIt_EvenThroughUnknownOnes()
    {
        // « Fonction carré » is fragile too, but the trouble starts in 4ème; « Factoriser » was never worked on.
        var gap = GapFinder.Find(Signe, All, Scores((Signe, 0.1), (Carre, 0.2), (Developper, 0.3)));

        Assert.Equal(Developper, gap!.Root);
        Assert.Equal(new[] { Developper, Factoriser, Carre, Signe }, gap.Path);
    }

    [Fact]
    public void AMasteredPrerequisite_ClosesItsBranch_AndUnknownOnesAreNotGaps()
    {
        Assert.Null(GapFinder.Find(Carre, All, Scores((Carre, 0.2), (Factoriser, 0.8), (Developper, 0.1))));
        Assert.Null(GapFinder.Find(Carre, All, Scores((Carre, 0.2))));
    }

    [Fact]
    public void ACycle_DoesNotLoop()
    {
        var a = new Notion { Id = Guid.NewGuid(), Title = "A", Chapter = Seconde };
        var b = N("B", Seconde, 2, a);
        a.Prerequisites.Add(new NotionPrerequisite { NotionId = a.Id, PrerequisiteNotionId = b.Id });
        var all = new[] { a, b }.ToDictionary(n => n.Id);

        Assert.Equal(b, GapFinder.Find(a, all, Scores((a, 0.1), (b, 0.1)))!.Root);
    }

    [Fact]
    public void TheSuggestions_AndTheStudyPlan_StartWithTheGap()
    {
        var mastery = Scores((Signe, 0.5), (Carre, 0.5), (Image, 0.9), (Developper, 0.2));

        var suggestion = CourseRecommender.Suggest(SchoolLevel.Seconde, All.Values.ToList(), mastery)[0];
        Assert.Equal(Developper, suggestion.Notion);
        Assert.Equal("Cette notion de 4ème te bloque pour « Fonction carré ».", suggestion.Reason);

        var plan = StudyPlanBuilder.Build([Carre, Signe], All.Values.ToList(), mastery, 3);
        Assert.Equal(Developper, plan[0].Notion);
        // « Factoriser » (3ème) was never worked on: nothing says he lacks it.
        Assert.DoesNotContain(plan, s => s.Notion == Factoriser);
    }

    private static LevelCheckQuestion Q(Notion notion, int order, int difficulty, bool? correct, Notion? probeFor = null) => new()
    {
        Id = Guid.NewGuid(), NotionId = notion.Id, NotionOrder = order, Difficulty = difficulty, Correct = correct,
        AskedOrder = correct is null ? null : 1, ProbeForNotionId = probeFor?.Id,
    };

    [Fact]
    public void TheDiagnostic_ChecksThePrerequisitesOfAFailedNotion_DeeperWhileTheyFail()
    {
        var questions = new List<LevelCheckQuestion> { Q(Carre, 1, 2, false), Q(Carre, 1, 1, false) };
        var first = LevelCheckRules.NextProbe(questions, All, Scores((Image, 0.9)));
        Assert.Equal((Factoriser, Carre), first!.Value);

        questions.AddRange([Q(Factoriser, 2, 2, false, Carre), Q(Factoriser, 2, 1, false, Carre)]);
        var second = LevelCheckRules.NextProbe(questions, All, Scores((Image, 0.9)));
        Assert.Equal((Developper, Factoriser), second!.Value);

        // Right at the first question: it holds, no second one, and the gap is the notion above it.
        questions.AddRange([Q(Developper, 3, 2, true, Factoriser), Q(Developper, 3, 3, null, Factoriser)]);
        Assert.Null(LevelCheckRules.Next(questions));
        Assert.Null(LevelCheckRules.NextProbe(questions, All, Scores((Image, 0.9))));
        Assert.Equal(5, LevelCheckRules.Total(questions));
        var gap = Assert.Single(LevelCheckRules.Gaps(questions, All));
        Assert.Equal((Factoriser, Carre), (gap.Root, gap.Blocked));
    }

    [Fact]
    public void AFragileOrMasteredNotion_IsNotProbed_AndTheChecksAreLimited()
    {
        Assert.Null(LevelCheckRules.NextProbe([Q(Carre, 1, 2, true), Q(Carre, 1, 3, false)], All, Scores()));

        var basics = Enumerable.Range(0, LevelCheckRules.MaxProbes + 1).Select(i => N($"Base {i}", Quatrieme, i + 1)).ToArray();
        var target = N("Cible", Seconde, 3, basics);
        var all = basics.Append(target).ToDictionary(n => n.Id);
        var questions = new List<LevelCheckQuestion> { Q(target, 1, 2, false) };
        for (var i = 0; i < LevelCheckRules.MaxProbes; i++)
            questions.Add(Q(LevelCheckRules.NextProbe(questions, all, Scores())!.Value.Notion, i + 2, 2, true, target));
        Assert.Null(LevelCheckRules.NextProbe(questions, all, Scores()));
    }

    [Fact]
    public void TheSeededGraph_NeverRequiresALaterClass_AndCoversEverySubject()
    {
        var levels = DevSeedData.Chapters.SelectMany(c => c.Notions.Select(n => (n.Key, c.Level, c.Subject))).ToDictionary(x => x.Key);
        Assert.All(DevSeedData.Prerequisites, e =>
            Assert.True(levels[e.PrerequisiteKey].Level <= levels[e.NotionKey].Level, $"{e.NotionKey} < {e.PrerequisiteKey}"));
        Assert.Equal(DevSeedData.Prerequisites.Count, DevSeedData.Prerequisites.Distinct().Count());

        // Most notions above 6ème are linked to something before them, in every subject.
        var linked = DevSeedData.Prerequisites.Select(e => e.NotionKey).ToHashSet();
        foreach (var subject in levels.Values.Where(x => x.Level > SchoolLevel.Sixieme).GroupBy(x => x.Subject))
            Assert.True(subject.Count(x => linked.Contains(x.Key)) >= subject.Count() / 2.0, subject.Key);
    }

    [Fact]
    public void TheSeeded2ndeStudent_IsSentBackToFactoring()
    {
        var adam = DevSeedData.Students.Single(s => s.Level == SchoolLevel.Seconde);
        var keys = new Dictionary<Guid, string>();
        var byKey = new Dictionary<string, Notion>();
        foreach (var chapter in DevSeedData.Chapters)
            foreach (var n in chapter.Notions)
            {
                var notion = new Notion { Id = Guid.NewGuid(), Title = n.Title, Chapter = new Chapter { SchoolLevel = chapter.Level } };
                byKey[n.Key] = notion;
                keys[notion.Id] = n.Key;
            }
        foreach (var e in DevSeedData.Prerequisites)
            byKey[e.NotionKey].Prerequisites.Add(new NotionPrerequisite { PrerequisiteNotionId = byKey[e.PrerequisiteKey].Id });

        var gap = GapFinder.Find(byKey["2nde.fonctions.carre"], byKey.Values.ToDictionary(n => n.Id),
            adam.Masteries.ToDictionary(m => byKey[m.NotionKey].Id, m => m.Score));
        Assert.Equal("3e.litteral.factoriser", keys[gap!.Root.Id]);
    }
}
