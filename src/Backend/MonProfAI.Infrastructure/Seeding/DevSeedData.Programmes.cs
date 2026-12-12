using MonProfAI.Domain.Entities;

namespace MonProfAI.Infrastructure.Seeding;

/// <summary>The subjects, and the prerequisites written for the 6ème to 3ème programmes.</summary>
public static partial class DevSeedData
{
    /// <summary>Codes match <see cref="SchoolSubjects.CodeFor"/>.</summary>
    public static readonly IReadOnlyList<SubjectData> Subjects = new[]
    {
        new SubjectData(SchoolSubjects.Maths, SubjectName),
        new SubjectData(SchoolSubjects.Francais, "Français"),
        new SubjectData(SchoolSubjects.HistoireGeo, "Histoire-Géographie"),
        new SubjectData(SchoolSubjects.Anglais, "Anglais"),
        new SubjectData(SchoolSubjects.Sciences, "Sciences et technologie"),
        new SubjectData(SchoolSubjects.Svt, "SVT"),
        new SubjectData(SchoolSubjects.PhysiqueChimie, "Physique-Chimie"),
        new SubjectData(SchoolSubjects.Technologie, "Technologie"),
    };

    private static ChapterData C(string subject, SchoolLevel level, int order, string title, params NotionData[] notions) =>
        new(level, order, title, notions, subject);

    private static NotionData N(string key, string title, string? description = null) => new(key, title, description);

    private static IEnumerable<PrerequisiteData> CollegePrerequisites() => new[]
    {
        // Maths 6ème
        new PrerequisiteData("6e.decimaux.comparer", "6e.decimaux.ecrire"),
        new PrerequisiteData("6e.decimaux.arrondir", "6e.decimaux.ecrire"),
        new PrerequisiteData("6e.calcul.division-decimale", "6e.calcul.euclidienne"),
        new PrerequisiteData("6e.fractions.egales", "6e.fractions.partage"),
        new PrerequisiteData("6e.fractions.quantite", "6e.fractions.partage"),
        new PrerequisiteData("6e.proportionnalite.calculer", "6e.proportionnalite.reconnaitre"),
        new PrerequisiteData("6e.angles.mesurer", "6e.angles.vocabulaire"),
        new PrerequisiteData("6e.symetrie.construire", "6e.geometrie.droites"),
        new PrerequisiteData("6e.mesures.aire", "6e.calcul.multiplier"),

        // Maths 5ème
        new PrerequisiteData("5e.relatifs.additionner", "5e.relatifs.comparer"),
        new PrerequisiteData("5e.fractions.comparer", "6e.fractions.egales"),
        new PrerequisiteData("5e.fractions.additionner", "6e.fractions.egales"),
        new PrerequisiteData("5e.fractions.multiplier", "6e.fractions.quantite"),
        new PrerequisiteData("5e.litteral.tester", "5e.litteral.expression"),
        new PrerequisiteData("5e.litteral.expression", "5e.calcul.priorites"),
        new PrerequisiteData("5e.proportionnalite.pourcentage", "6e.proportionnalite.pourcentage"),
        new PrerequisiteData("5e.triangles.construire", "6e.angles.mesurer"),
        new PrerequisiteData("5e.aires.parallelogramme", "6e.mesures.aire"),
        new PrerequisiteData("5e.volumes.prisme", "6e.mesures.volume"),
        new PrerequisiteData("5e.probas.calculer", "5e.probas.vocabulaire"),

        // From 5ème to 4ème
        new PrerequisiteData("4e.relatifs.multiplier", "5e.relatifs.additionner"),
        new PrerequisiteData("4e.fractions.additionner", "5e.fractions.additionner"),
        new PrerequisiteData("4e.equations.tester", "5e.litteral.tester"),
        new PrerequisiteData("4e.litteral.developper", "5e.litteral.distributivite"),

        // Other subjects
        new PrerequisiteData("6e.fr.accord-sujet-verbe", "6e.fr.sujet-verbe"),
        new PrerequisiteData("5e.fr.participe-passe", "5e.fr.passe-compose"),
        new PrerequisiteData("5e.fr.cod-coi", "6e.fr.sujet-verbe"),
        new PrerequisiteData("5e.en.preterit-questions", "5e.en.preterit"),
        new PrerequisiteData("5e.en.simple-vs-ing", "6e.en.present-simple"),
        new PrerequisiteData("5e.pc.vitesse", "5e.pc.mouvement"),
    };
}
