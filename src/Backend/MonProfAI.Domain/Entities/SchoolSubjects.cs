namespace MonProfAI.Domain.Entities;

/// <summary>
/// Closed list of the subjects a learner picks during onboarding: the subjects he works on with the tutor.
/// Kept closed on purpose: the platform targets minors, so we never store free text here (GDPR data minimisation).
/// </summary>
public static class SchoolSubjects
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Mathématiques",
        "Français",
        "Histoire-Géographie",
        "Anglais",
        "SVT",
        "Physique-Chimie",
        "Technologie",
        "Autre",
    };

    /// <summary>The subjects of the questionnaire for a class: technologie is taught in collège only.</summary>
    public static IReadOnlyList<string> ForLevel(SchoolLevel level) =>
        LearningGoals.IsLycee(level) ? All.Where(s => s != "Technologie").ToList() : All;

    // Codes of the subjects of the notion referential (Subject.Code).
    public const string Maths = "maths";
    public const string Francais = "francais";
    public const string HistoireGeo = "histoire-geo";
    public const string Anglais = "anglais";
    public const string Sciences = "sciences";
    public const string Svt = "svt";
    public const string PhysiqueChimie = "physique-chimie";
    public const string Technologie = "technologie";

    /// <summary>
    /// The referential subject a questionnaire subject stands for in a class. In 6ème, SVT, physique-chimie and
    /// technologie are one subject, « Sciences et technologie » (cycle 3). Null for « Autre ».
    /// </summary>
    public static string? CodeFor(string subject, SchoolLevel level) => subject switch
    {
        "Mathématiques" => Maths,
        "Français" => Francais,
        "Histoire-Géographie" => HistoireGeo,
        "Anglais" => Anglais,
        "SVT" => level == SchoolLevel.Sixieme ? Sciences : Svt,
        "Physique-Chimie" => level == SchoolLevel.Sixieme ? Sciences : PhysiqueChimie,
        "Technologie" => level == SchoolLevel.Sixieme ? Sciences : Technologie,
        _ => null,
    };
}
