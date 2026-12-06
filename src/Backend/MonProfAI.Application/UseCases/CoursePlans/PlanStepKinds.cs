using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CoursePlans;

/// <summary>The kinds of plan steps, as the tutor and the page name them.</summary>
public static class PlanStepKinds
{
    public const string Diagnostic = "diagnostic";
    public const string Reminder = "rappel";
    public const string Lesson = "cours";
    public const string Example = "exemple";
    public const string GuidedExercise = "exercice_guide";
    public const string Understand = "comprendre_enonce";
    public const string Method = "methode";
    public const string GuidedSteps = "etapes_guidees";
    public const string Check = "verification";
    public const string TwinExercise = "exercice_jumeau";
    public const string Series = "serie";
    public const string Review = "reprise";
    public const string MockTest = "sujet_type";
    public const string Flashcards = "flashcards";
    public const string Summary = "bilan";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        Diagnostic, Reminder, Lesson, Example, GuidedExercise, Understand, Method, GuidedSteps, Check, TwinExercise,
        Series, Review, MockTest, Flashcards, Summary,
    };

    /// <summary>Steps whose outcome tells about the student's understanding: finishing them moves his mastery.</summary>
    public static readonly IReadOnlySet<string> Assessed = new HashSet<string> { Diagnostic, Reminder, Lesson, Review };

    public static string TypeName(CoursePlanType type) => type switch
    {
        CoursePlanType.Notion => "notion",
        CoursePlanType.Exercise => "exercice",
        CoursePlanType.Practice => "entrainement",
        CoursePlanType.Revision => "revision",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public static CoursePlanType? ParseType(string? name) => name switch
    {
        "notion" => CoursePlanType.Notion,
        "exercice" => CoursePlanType.Exercise,
        "entrainement" => CoursePlanType.Practice,
        "revision" => CoursePlanType.Revision,
        _ => null,
    };

    public static string StatusName(PlanStepStatus status) => status switch
    {
        PlanStepStatus.ToDo => "a_faire",
        PlanStepStatus.InProgress => "en_cours",
        PlanStepStatus.Done => "faite",
        PlanStepStatus.Skipped => "sautee",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
