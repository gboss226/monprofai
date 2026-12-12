using MonProfAI.Domain.Entities;

namespace MonProfAI.Infrastructure.Seeding;

/// <summary>
/// Test data loaded by <see cref="DevDataSeeder"/>: the programme of every class and subject, its prerequisite graph and
/// a few fictional students.
/// Never used outside the Development environment.
/// </summary>
public static partial class DevSeedData
{
    public const string SubjectCode = "maths";
    public const string SubjectName = "Mathématiques";

    /// <summary>Shared password of every seeded student. Documented in the README.</summary>
    public const string StudentPassword = "Eleve2026!";

    public sealed record NotionData(string Key, string Title, string? Description = null);

    /// <param name="Subject">Code of the subject (<see cref="Subjects"/>), maths by default.</param>
    public sealed record ChapterData(SchoolLevel Level, int Order, string Title, IReadOnlyList<NotionData> Notions, string Subject = SubjectCode);

    public sealed record SubjectData(string Code, string Name);

    /// <summary>A prerequisite edge: <c>NotionKey</c> requires <c>PrerequisiteKey</c>.</summary>
    public sealed record PrerequisiteData(string NotionKey, string PrerequisiteKey);

    public sealed record MasteryData(string NotionKey, double Score, int Attempts, int DaysAgo);

    public sealed record StudentData(
        string Email,
        string FullName,
        SchoolLevel Level,
        IReadOnlyList<string> StrugglingSubjects,
        LearningGoal? Goal,
        LearningStyle? Style,
        string? Objectives,
        bool OnboardingCompleted,
        IReadOnlyList<MasteryData> Masteries);

    /// <summary>Every chapter, from 6ème to Terminale, for every subject of the questionnaire (<see cref="ProgrammeChapters"/>).</summary>
    public static readonly IReadOnlyList<ChapterData> Chapters = ProgrammeChapters().ToList();

    public static readonly IReadOnlyList<PrerequisiteData> Prerequisites = MathsPrerequisites().Concat(CollegePrerequisites()).Concat(MorePrerequisites())
        .Concat(GraphPrerequisites()).Concat(ProgrammePrerequisites()).Distinct().ToList();

    private static IEnumerable<PrerequisiteData> MathsPrerequisites() => new[]
    {
        // 4ème
        new PrerequisiteData("4e.relatifs.diviser", "4e.relatifs.multiplier"),
        new PrerequisiteData("4e.fractions.diviser", "4e.fractions.multiplier"),
        new PrerequisiteData("4e.puissances.scientifique", "4e.puissances.dix"),
        new PrerequisiteData("4e.litteral.double", "4e.litteral.developper"),
        new PrerequisiteData("4e.litteral.factoriser", "4e.litteral.developper"),
        new PrerequisiteData("4e.equations.resoudre", "4e.litteral.reduire"),
        new PrerequisiteData("4e.equations.probleme", "4e.equations.resoudre"),
        new PrerequisiteData("4e.pythagore.longueur", "4e.puissances.racine"),
        new PrerequisiteData("4e.pythagore.reciproque", "4e.pythagore.longueur"),

        // 3ème, often building on 4ème
        new PrerequisiteData("3e.arithmetique.decomposition", "3e.arithmetique.premiers"),
        new PrerequisiteData("3e.arithmetique.irreductible", "3e.arithmetique.decomposition"),
        new PrerequisiteData("3e.litteral.identite", "4e.litteral.double"),
        new PrerequisiteData("3e.litteral.factoriser", "4e.litteral.factoriser"),
        new PrerequisiteData("3e.equations.produit", "3e.litteral.factoriser"),
        new PrerequisiteData("3e.equations.produit", "4e.equations.resoudre"),
        new PrerequisiteData("3e.equations.carre", "4e.puissances.racine"),
        new PrerequisiteData("3e.equations.inequation", "4e.equations.resoudre"),
        new PrerequisiteData("3e.fonctions.lineaire", "3e.fonctions.image"),
        new PrerequisiteData("3e.fonctions.lineaire", "4e.proportionnalite.graphique"),
        new PrerequisiteData("3e.fonctions.affine", "3e.fonctions.lineaire"),
        new PrerequisiteData("3e.thales.longueur", "4e.proportionnalite.quatrieme"),
        new PrerequisiteData("3e.thales.reciproque", "3e.thales.longueur"),
        new PrerequisiteData("3e.trigo.longueur", "4e.pythagore.longueur"),
        new PrerequisiteData("3e.trigo.angle", "3e.trigo.longueur"),
        new PrerequisiteData("3e.transformations.semblables", "3e.thales.longueur"),
        new PrerequisiteData("3e.probas.deux-epreuves", "4e.probas.calculer"),
        new PrerequisiteData("3e.stats.etendue", "4e.stats.mediane"),

        // 2nde, building on the collège
        new PrerequisiteData("2nde.vecteurs.somme", "2nde.vecteurs.translation"),
        new PrerequisiteData("2nde.vecteurs.coordonnees", "2nde.vecteurs.translation"),
        new PrerequisiteData("2nde.vecteurs.colinearite", "2nde.vecteurs.coordonnees"),
        new PrerequisiteData("2nde.reperee.distance", "4e.pythagore.longueur"),
        new PrerequisiteData("2nde.reperee.droites", "3e.fonctions.affine"),
        new PrerequisiteData("2nde.fonctions.carre", "3e.equations.carre"),
        new PrerequisiteData("2nde.equations.graphique", "3e.fonctions.image"),
        new PrerequisiteData("2nde.equations.signe", "3e.equations.inequation"),

        // 1ère
        new PrerequisiteData("1ere.second-degre.canonique", "3e.litteral.identite"),
        new PrerequisiteData("1ere.second-degre.discriminant", "1ere.second-degre.canonique"),
        new PrerequisiteData("1ere.second-degre.discriminant", "3e.equations.produit"),
        new PrerequisiteData("1ere.second-degre.signe", "1ere.second-degre.discriminant"),
        new PrerequisiteData("1ere.second-degre.signe", "2nde.equations.signe"),
        new PrerequisiteData("1ere.trigo.radian", "3e.trigo.angle"),
        new PrerequisiteData("1ere.trigo.cos-sin", "1ere.trigo.radian"),
        new PrerequisiteData("1ere.trigo.remarquables", "1ere.trigo.cos-sin"),
        new PrerequisiteData("1ere.derivation.tangente", "2nde.reperee.droites"),
        new PrerequisiteData("1ere.derivation.usuelles", "1ere.derivation.tangente"),
        new PrerequisiteData("1ere.derivation.variations", "1ere.derivation.usuelles"),
        new PrerequisiteData("1ere.produit-scalaire.definition", "2nde.vecteurs.somme"),
        new PrerequisiteData("1ere.produit-scalaire.coordonnees", "1ere.produit-scalaire.definition"),
        new PrerequisiteData("1ere.produit-scalaire.coordonnees", "2nde.vecteurs.coordonnees"),

        // Terminale
        new PrerequisiteData("tle.limites.tvi", "tle.limites.fonctions"),
        new PrerequisiteData("tle.ln.proprietes", "tle.ln.fonction"),
        new PrerequisiteData("tle.complexes.plan", "tle.complexes.algebrique"),
        new PrerequisiteData("tle.complexes.plan", "2nde.vecteurs.coordonnees"),
        new PrerequisiteData("tle.complexes.module-argument", "tle.complexes.plan"),
        new PrerequisiteData("tle.complexes.module-argument", "2nde.reperee.distance"),
        new PrerequisiteData("tle.complexes.module-argument", "1ere.trigo.cos-sin"),
        new PrerequisiteData("tle.complexes.trigonometrique", "tle.complexes.module-argument"),
        new PrerequisiteData("tle.complexes.trigonometrique", "1ere.trigo.remarquables"),
        new PrerequisiteData("tle.complexes.exponentielle", "tle.complexes.trigonometrique"),
        new PrerequisiteData("tle.integrales.aire", "tle.integrales.primitives"),
    };

    /// <summary>The administrator of the dev data (same password): he sees the statistics at /admin.</summary>
    public const string AdminEmail = "admin@monprofai.test";

    /// <summary>Fictional parents, same password, already linked to their children: one with two, one with one.</summary>
    public static readonly IReadOnlyList<(string Email, string FullName, string[] Children)> Parents = new[]
    {
        ("claire.parent@monprofai.test", "Claire Girard", new[] { "adam.2nde@monprofai.test", "lina.terminale@monprofai.test" }),
        ("marc.parent@monprofai.test", "Marc Moreau", new[] { "ines.4e@monprofai.test" }),
    };

    /// <summary>Fictional students. Emails use the reserved <c>.test</c> domain so they can never reach a real inbox.</summary>
    public static readonly IReadOnlyList<StudentData> Students = new[]
    {
        // 4ème, onboarding done, struggling with fractions.
        new StudentData(
            Email: "ines.4e@monprofai.test",
            FullName: "Inès Moreau",
            Level: SchoolLevel.Quatrieme,
            StrugglingSubjects: new[] { "Mathématiques", "Physique-Chimie" },
            Goal: LearningGoal.ImproveGrades,
            Style: LearningStyle.ConcreteExamples,
            Objectives: "Ne plus avoir peur des fractions.",
            OnboardingCompleted: true,
            Masteries: new[]
            {
                new MasteryData("4e.relatifs.multiplier", 0.80, 6, 3),
                new MasteryData("4e.relatifs.diviser", 0.65, 4, 3),
                new MasteryData("4e.fractions.additionner", 0.35, 5, 1),
                new MasteryData("4e.fractions.multiplier", 0.50, 3, 1),
                new MasteryData("4e.puissances.dix", 0.60, 2, 7),
            }),

        // 3ème preparing the brevet, solid on 4ème, discovering 3ème notions.
        new StudentData(
            Email: "hugo.3e@monprofai.test",
            FullName: "Hugo Lefèvre",
            Level: SchoolLevel.Troisieme,
            StrugglingSubjects: new[] { "Mathématiques" },
            Goal: LearningGoal.Brevet,
            Style: LearningStyle.Diagrams,
            Objectives: "Avoir au moins 15 en maths au brevet.",
            OnboardingCompleted: true,
            Masteries: new[]
            {
                new MasteryData("4e.litteral.double", 0.90, 8, 20),
                new MasteryData("4e.equations.resoudre", 0.75, 7, 15),
                new MasteryData("4e.pythagore.longueur", 0.95, 9, 30),
                new MasteryData("4e.proportionnalite.quatrieme", 0.85, 5, 25),
                new MasteryData("3e.thales.longueur", 0.60, 4, 2),
                new MasteryData("3e.fonctions.image", 0.40, 3, 1),
                new MasteryData("3e.trigo.longueur", 0.20, 2, 0),
            }),

        // 2nde, stuck on functions because of the calcul littéral of 3ème: what the knowledge graph is for.
        new StudentData(
            Email: "adam.2nde@monprofai.test",
            FullName: "Adam Girard",
            Level: SchoolLevel.Seconde,
            StrugglingSubjects: new[] { "Mathématiques", "Physique-Chimie" },
            Goal: LearningGoal.ImproveGrades,
            Style: LearningStyle.ConcreteExamples,
            Objectives: "Comprendre les fonctions.",
            OnboardingCompleted: true,
            Masteries: new[]
            {
                new MasteryData("4e.litteral.developper", 0.80, 5, 90),
                new MasteryData("4e.equations.resoudre", 0.78, 5, 80),
                new MasteryData("3e.fonctions.image", 0.76, 4, 40),
                new MasteryData("3e.litteral.identite", 0.80, 4, 35),
                new MasteryData("3e.litteral.factoriser", 0.20, 4, 30),
                new MasteryData("2nde.fonctions.carre", 0.25, 3, 2),
                new MasteryData("2nde.equations.signe", 0.30, 2, 1),
            }),

        // Terminale with maths expertes, working on complex numbers.
        new StudentData(
            Email: "lina.terminale@monprofai.test",
            FullName: "Lina Petit",
            Level: SchoolLevel.Terminale,
            StrugglingSubjects: new[] { "Mathématiques" },
            Goal: LearningGoal.Bac,
            Style: LearningStyle.Diagrams,
            Objectives: "Comprendre les nombres complexes avant le bac.",
            OnboardingCompleted: true,
            Masteries: new[]
            {
                new MasteryData("2nde.vecteurs.coordonnees", 0.85, 6, 60),
                new MasteryData("2nde.reperee.distance", 0.80, 5, 60),
                new MasteryData("1ere.trigo.cos-sin", 0.55, 4, 40),
                new MasteryData("tle.complexes.algebrique", 0.70, 5, 6),
                new MasteryData("tle.complexes.plan", 0.45, 2, 2),
            }),

        // 6ème, three subjects: the home page, the programme and Paul follow them.
        new StudentData(
            Email: "noah.sixieme@monprofai.test",
            FullName: "Noah Petit",
            Level: SchoolLevel.Sixieme,
            StrugglingSubjects: new[] { "Mathématiques", "Français", "SVT" },
            Goal: LearningGoal.ImproveGrades,
            Style: LearningStyle.ConcreteExamples,
            Objectives: "Bien commencer le collège.",
            OnboardingCompleted: true,
            Masteries: new[]
            {
                new MasteryData("6e.decimaux.ecrire", 0.80, 4, 5),
                new MasteryData("6e.fractions.partage", 0.45, 3, 2),
                new MasteryData("6e.fr.classes", 0.60, 2, 3),
            }),

        // Fresh account that has not filled in the onboarding questionnaire yet.
        new StudentData(
            Email: "sacha.nouveau@monprofai.test",
            FullName: "Sacha Bernard",
            Level: SchoolLevel.Sixieme,
            StrugglingSubjects: Array.Empty<string>(),
            Goal: null,
            Style: null,
            Objectives: null,
            OnboardingCompleted: false,
            Masteries: Array.Empty<MasteryData>()),
    };
}
