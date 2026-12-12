using System.Text.Json;
using MonProfAI.Application.UseCases.LevelChecks;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.LevelChecks;

public class LevelCheckRulesTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    private static List<LevelCheckQuestion> Pool() =>
        [.. new[] { (A, 1), (B, 2) }.SelectMany(n => new[] { 1, 2, 3 }.Select(d =>
            new LevelCheckQuestion { Id = Guid.NewGuid(), NotionId = n.Item1, NotionOrder = n.Item2, Difficulty = d, Kind = "qcm", Question = $"{d}" }))];

    private static LevelCheckQuestion Ask(List<LevelCheckQuestion> pool, bool? right)
    {
        var q = LevelCheckRules.Next(pool)!;
        q.AskedOrder = pool.Max(x => x.AskedOrder ?? 0) + 1;
        q.Correct = right;
        return q;
    }

    [Fact]
    public void EachNotionGetsAMediumQuestion_ThenHarderAfterARightAnswer_EasierAfterAWrongOne()
    {
        var pool = Pool();
        var first = Ask(pool, true);
        Assert.Equal((A, 2), (first.NotionId, first.Difficulty));
        var second = Ask(pool, false);
        Assert.Equal((B, 2), (second.NotionId, second.Difficulty));

        var third = Ask(pool, true);
        Assert.Equal((A, 3), (third.NotionId, third.Difficulty));
        var fourth = Ask(pool, true);
        Assert.Equal((B, 1), (fourth.NotionId, fourth.Difficulty));
        Assert.Null(LevelCheckRules.Next(pool));

        Assert.Equal(NotionLevels.Mastered, LevelCheckRules.Level(pool.Where(q => q.NotionId == A)));
        Assert.Equal(NotionLevels.Fragile, LevelCheckRules.Level(pool.Where(q => q.NotionId == B)));
        Assert.Equal(4, LevelCheckRules.Total(pool));
    }

    [Fact]
    public void TwoWrongAnswers_MeanToReview_AndAMissingFollowUpEndsTheNotion()
    {
        var pool = Pool().Where(q => !(q.NotionId == A && q.Difficulty == 1)).ToList();
        Ask(pool, false);
        Ask(pool, false);
        // A has no easier question: only B gets a second one.
        var next = Ask(pool, false);
        Assert.Equal((B, 1), (next.NotionId, next.Difficulty));
        Assert.Null(LevelCheckRules.Next(pool));
        Assert.Equal(NotionLevels.ToReview, LevelCheckRules.Level(pool.Where(q => q.NotionId == A)));
        Assert.Equal(NotionLevels.ToReview, LevelCheckRules.Level(pool.Where(q => q.NotionId == B)));
    }

    [Theory]
    [InlineData(null, NotionLevels.Mastered, 0.8)]
    [InlineData(0.9, NotionLevels.Mastered, 0.9)]
    [InlineData(null, NotionLevels.Fragile, 0.45)]
    [InlineData(0.85, NotionLevels.Fragile, 0.6)]
    [InlineData(null, NotionLevels.ToReview, 0.15)]
    [InlineData(0.7, NotionLevels.ToReview, 0.3)]
    public void TheLevelMovesTheMastery(double? previous, string level, double expected) =>
        Assert.Equal(expected, LevelCheckRules.Mastery(previous, level), 3);

    [Fact]
    public void Parse_KeepsOneQuestionPerDifficulty_AndShufflesTheChoicesWithTheirMistakes()
    {
        using var doc = JsonDocument.Parse("""
            [{"niveau":1,"type":"qcm","question":"Q1","choix":["Bon","Faux calcul","Faux notion","Faux méthode"],"erreurs":["","calcul","notion","méthode"],"bonne":0,"explication":"E"},
             {"niveau":1,"type":"courte","question":"Doublon","reponse":"x","explication":""},
             {"niveau":2,"type":"courte","question":"Q2","reponse":"3/4","explication":"E2"},
             {"niveau":3,"type":"courte","question":"Sans réponse","explication":""},
             {"niveau":3,"type":"qcm","question":"Q3","choix":["a","a","b","c"],"bonne":0}]
            """);
        var questions = LevelCheckPrompts.Parse(doc.RootElement, new Random(3));
        Assert.Equal(new[] { 1, 2 }, questions.Select(q => q.Difficulty));

        var qcm = questions[0];
        var choices = JsonSerializer.Deserialize<List<string>>(qcm.ChoicesJson!)!;
        var errors = JsonSerializer.Deserialize<List<string>>(qcm.ChoiceErrorsJson!)!;
        Assert.Equal("Bon", choices[qcm.CorrectIndex!.Value]);
        Assert.Equal("", errors[qcm.CorrectIndex.Value]);
        Assert.Equal("calcul", errors[choices.IndexOf("Faux calcul")]);
        Assert.Equal("methode", errors[choices.IndexOf("Faux méthode")]);
        Assert.Equal(("courte", "3/4"), (questions[1].Kind, questions[1].ExpectedAnswer));
    }

    [Theory]
    [InlineData("0,75", "0.75", true)]
    [InlineData(" 3 / 4 ", "3/4", true)]
    [InlineData("Le numérateur.", "le numérateur", true)]
    [InlineData("4/3", "3/4", false)]
    public void ASameShortAnswer_IsRightWithoutAskingPaul(string given, string expected, bool same) =>
        Assert.Equal(same, LevelCheckPrompts.SameAnswer(given, expected));
}
