using MonProfAI.Application.UseCases.CoursePlans;
using Xunit;

namespace MonProfAI.Tests.CoursePlans;

public class IntentDetectorTests
{
    [Theory]
    [InlineData("salut")]
    [InlineData("Bonjour Paul !")]
    [InlineData("je sais pas")]
    [InlineData("Je ne sais pas trop, choisis")]
    [InlineData("comme tu veux")]
    public void Nothing_InParticular(string message)
    {
        var intent = IntentDetector.Detect(message);
        Assert.Equal((StudentIntent.None, true), (intent.Intent, intent.Sure));
    }

    [Theory]
    [InlineData("je veux travailler les nombres complexes", "nombres complexes")]
    [InlineData("J'aimerais comprendre les dérivées", "derivees")]
    [InlineData("on peut revoir le théorème de Pythagore ?", "theoreme de pythagore")]
    [InlineData("explique-moi les suites géométriques", "suites geometriques")]
    public void ANotion(string message, string topic)
    {
        var intent = IntentDetector.Detect(message);
        Assert.Equal((StudentIntent.Notion, true, topic), (intent.Intent, intent.Sure, intent.Topic));
    }

    [Theory]
    [InlineData("Résoudre dans C l'équation $z^2 + 4 = 0$.")]
    [InlineData("Soit f(x) = 3x^2 - 2x + 1. Calculer f'(x) et étudier les variations de f.")]
    [InlineData("j'ai un exercice sur les fractions que je comprends pas")]
    [InlineData("Montrer que la suite u définie par u0 = 1 et un+1 = 2un + 3 est croissante")]
    public void AnExercise(string message)
    {
        Assert.Equal(StudentIntent.Exercise, IntentDetector.Detect(message).Intent);
    }

    [Fact]
    public void APhoto_IsAnExercise()
    {
        Assert.Equal(StudentIntent.Exercise, IntentDetector.Detect("Voici ma copie", hasImage: true).Intent);
        Assert.Equal(StudentIntent.Exercise, IntentDetector.Detect("", hasImage: true).Intent);
    }

    [Theory]
    [InlineData("donne-moi des exos", null)]
    [InlineData("Je veux m'entraîner sur les probabilités", "probabilites")]
    [InlineData("propose-moi une série d'exercices sur les vecteurs", "vecteurs")]
    public void Practice(string message, string? topic)
    {
        var intent = IntentDetector.Detect(message);
        Assert.Equal((StudentIntent.Practice, topic), (intent.Intent, intent.Topic));
    }

    [Theory]
    [InlineData("j'ai un DS jeudi sur les dérivées", "derivees", "jeudi")]
    [InlineData("contrôle demain sur les fonctions exponentielles", "fonctions exponentielles", "demain")]
    [InlineData("Je dois réviser le bac de maths", "bac de maths", null)]
    public void ARevision(string message, string? topic, string? when)
    {
        var intent = IntentDetector.Detect(message);
        Assert.Equal((StudentIntent.Revision, topic, when), (intent.Intent, intent.Topic, intent.When));
    }

    [Theory]
    [InlineData("c'est quoi un conjugué ?")]
    [InlineData("Qu'est-ce qu'une primitive")]
    [InlineData("pourquoi on change le sens de l'inégalité quand on multiplie par un négatif ?")]
    [InlineData("comment on calcule le module d'un complexe ?")]
    public void AQuestion(string message)
    {
        Assert.Equal(StudentIntent.Question, IntentDetector.Detect(message).Intent);
    }

    [Theory]
    [InlineData("les complexes")]
    [InlineData("trigo")]
    public void AFewWords_AreProbablyANotion_ButNotSure(string message)
    {
        var intent = IntentDetector.Detect(message);
        Assert.Equal((StudentIntent.Notion, false), (intent.Intent, intent.Sure));
    }

    [Fact]
    public void ALongVagueMessage_IsUnclear()
    {
        var intent = IntentDetector.Detect("bah en fait je suis un peu perdu en ce moment avec tout ce qu'on fait en cours et tout");
        Assert.Equal((StudentIntent.None, false), (intent.Intent, intent.Sure));
        Assert.Contains("UNE question courte", IntentDetector.Describe(intent));
    }

    [Fact]
    public void AChangeOfSubject_IsNoticed()
    {
        var intent = IntentDetector.Detect("finalement je préfère travailler les intégrales");
        Assert.True(intent.ChangesSubject);
        Assert.Equal(StudentIntent.Notion, intent.Intent);
        Assert.Contains("remplacer_plan", IntentDetector.Describe(intent));
    }
}
