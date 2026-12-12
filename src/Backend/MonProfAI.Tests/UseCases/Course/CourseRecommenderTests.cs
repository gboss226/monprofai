using MonProfAI.Application.UseCases.Course;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.UseCases.Course;

public class CourseRecommenderTests
{
    private static readonly Chapter Racines = new() { Title = "Puissances", SchoolLevel = SchoolLevel.Quatrieme, Order = 3 };
    private static readonly Chapter Pythagore = new() { Title = "Pythagore", SchoolLevel = SchoolLevel.Quatrieme, Order = 7 };
    private static readonly Chapter Trigo = new() { Title = "Trigonométrie", SchoolLevel = SchoolLevel.Troisieme, Order = 6 };

    private static Notion N(string title, Chapter chapter, int order, params Notion[] prerequisites)
    {
        var notion = new Notion { Id = Guid.NewGuid(), Title = title, Chapter = chapter, Order = order };
        foreach (var p in prerequisites)
            notion.Prerequisites.Add(new NotionPrerequisite { NotionId = notion.Id, PrerequisiteNotionId = p.Id, PrerequisiteNotion = p });
        return notion;
    }

    private static readonly Notion Racine = N("Racine carrée", Racines, 4);
    private static readonly Notion Longueur = N("Calculer une longueur", Pythagore, 1, Racine);
    private static readonly Notion Reciproque = N("Réciproque", Pythagore, 2, Longueur);
    private static readonly Notion Cosinus = N("Cosinus", Trigo, 1, Longueur);
    private static readonly Notion[] All = { Racine, Longueur, Reciproque, Cosinus };

    private static IReadOnlyList<NotionSuggestion> Suggest(SchoolLevel level, params (Notion Notion, double Score)[] scores) =>
        CourseRecommender.Suggest(level, All, scores.ToDictionary(s => s.Notion.Id, s => s.Score));

    [Fact]
    public void AFragilePrerequisiteOfANotionInProgress_ComesFirst()
    {
        var suggestions = Suggest(SchoolLevel.Quatrieme, (Racine, 0.2), (Longueur, 0.5));

        Assert.Equal(Racine, suggestions[0].Notion);
        Assert.Contains("te bloque pour « Calculer une longueur »", suggestions[0].Reason);
        Assert.Equal(Longueur, suggestions[1].Notion);
    }

    [Fact]
    public void NewNotions_NeedTheirPrerequisitesMastered()
    {
        var notReady = Suggest(SchoolLevel.Quatrieme, (Racine, 0.9), (Longueur, 0.6));
        Assert.DoesNotContain(notReady, s => s.Notion == Reciproque);

        var ready = Suggest(SchoolLevel.Quatrieme, (Racine, 0.9), (Longueur, 0.9));
        Assert.Contains(ready, s => s.Notion == Reciproque && s.Mastery is null);
    }

    [Fact]
    public void ABeginner_StartsWithTheFirstNotionWithoutPrerequisite()
    {
        var suggestions = Suggest(SchoolLevel.Quatrieme);

        Assert.Equal(Racine, Assert.Single(suggestions).Notion);
        Assert.Equal("Nouvelle notion du programme.", suggestions[0].Reason);
    }

    [Fact]
    public void OnlyTheStudentsClass_IsSuggested_ExceptBlockingPrerequisites()
    {
        var suggestions = Suggest(SchoolLevel.Troisieme, (Longueur, 0.3), (Cosinus, 0.5));

        Assert.Equal(new[] { Longueur, Cosinus }, suggestions.Select(s => s.Notion));
    }

    [Fact]
    public void WithoutAKnownClass_EveryClassIsConsidered_InProgrammeOrder()
    {
        var suggestions = CourseRecommender.Suggest(null, All, new Dictionary<Guid, double> { [Cosinus.Id] = 0.5 });

        Assert.Equal(new[] { Cosinus, Racine }, suggestions.Select(s => s.Notion));
    }

    [Fact]
    public void MasteredNotions_AreNotSuggested()
    {
        var suggestions = Suggest(SchoolLevel.Quatrieme, (Racine, 0.95), (Longueur, 0.9), (Reciproque, 0.8));

        Assert.Empty(suggestions);
    }
}
