using MonProfAI.Domain.Entities;

namespace MonProfAI.Infrastructure.Seeding;

/// <summary>
/// Test data loaded by <see cref="DevDataSeeder"/>: the maths referential for 4ème and 3ème
/// (split following the cycle 4 "repères annuels de progression") and a few fictional students.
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

    /// <summary>Every chapter, from 6ème to Terminale, for every subject of the questionnaire.</summary>
    public static readonly IReadOnlyList<ChapterData> Chapters = MathsChapters().Concat(CollegeChapters()).Concat(MoreChapters()).ToList();

    private static IEnumerable<ChapterData> MathsChapters() => new[]
    {
        // ---------- 4ème ----------
        new ChapterData(SchoolLevel.Quatrieme, 1, "Nombres relatifs", new[]
        {
            new NotionData("4e.relatifs.multiplier", "Multiplier des nombres relatifs", "Règle des signes pour un produit de deux ou plusieurs facteurs."),
            new NotionData("4e.relatifs.diviser", "Diviser des nombres relatifs", "Quotient de deux nombres relatifs et règle des signes."),
            new NotionData("4e.relatifs.priorites", "Enchaîner des opérations sur les relatifs", "Priorités opératoires avec des nombres relatifs."),
        }),
        new ChapterData(SchoolLevel.Quatrieme, 2, "Fractions", new[]
        {
            new NotionData("4e.fractions.additionner", "Additionner et soustraire des fractions", "Mise au même dénominateur dans le cas général."),
            new NotionData("4e.fractions.multiplier", "Multiplier des fractions", "Produit de deux fractions et simplification."),
            new NotionData("4e.fractions.diviser", "Diviser par une fraction", "Diviser par un nombre revient à multiplier par son inverse."),
        }),
        new ChapterData(SchoolLevel.Quatrieme, 3, "Puissances", new[]
        {
            new NotionData("4e.puissances.exposant", "Puissances d'exposant entier positif", "Notation aⁿ et calculs simples."),
            new NotionData("4e.puissances.dix", "Puissances de 10", "Exposants positifs et négatifs, préfixes de nano à giga."),
            new NotionData("4e.puissances.scientifique", "Écriture scientifique", "Écrire un nombre sous la forme a × 10ⁿ avec 1 ≤ a < 10."),
            new NotionData("4e.puissances.racine", "Carré et racine carrée", "Racine carrée d'un nombre positif, carrés parfaits."),
        }),
        new ChapterData(SchoolLevel.Quatrieme, 4, "Calcul littéral", new[]
        {
            new NotionData("4e.litteral.reduire", "Réduire une expression littérale", "Regrouper les termes semblables."),
            new NotionData("4e.litteral.developper", "Développer avec la simple distributivité", "k(a + b) = ka + kb."),
            new NotionData("4e.litteral.factoriser", "Factoriser par un facteur commun", "ka + kb = k(a + b)."),
            new NotionData("4e.litteral.double", "Développer avec la double distributivité", "(a + b)(c + d) = ac + ad + bc + bd."),
        }),
        new ChapterData(SchoolLevel.Quatrieme, 5, "Équations du premier degré", new[]
        {
            new NotionData("4e.equations.tester", "Tester si un nombre est solution", "Remplacer l'inconnue et comparer les deux membres."),
            new NotionData("4e.equations.resoudre", "Résoudre une équation du premier degré", "Équations de la forme ax + b = cx + d."),
            new NotionData("4e.equations.probleme", "Mettre un problème en équation", "Choisir l'inconnue, écrire l'équation, conclure."),
        }),
        new ChapterData(SchoolLevel.Quatrieme, 6, "Proportionnalité", new[]
        {
            new NotionData("4e.proportionnalite.quatrieme", "Calculer une quatrième proportionnelle", "Produit en croix et coefficient de proportionnalité."),
            new NotionData("4e.proportionnalite.pourcentage", "Appliquer un pourcentage", "Calculer une augmentation ou une réduction en pourcentage."),
            new NotionData("4e.proportionnalite.graphique", "Reconnaître une situation de proportionnalité sur un graphique", "Points alignés sur une droite passant par l'origine."),
        }),
        new ChapterData(SchoolLevel.Quatrieme, 7, "Théorème de Pythagore", new[]
        {
            new NotionData("4e.pythagore.longueur", "Calculer une longueur avec le théorème de Pythagore", "Dans un triangle rectangle, calculer l'hypoténuse ou un côté de l'angle droit."),
            new NotionData("4e.pythagore.reciproque", "Démontrer qu'un triangle est rectangle", "Réciproque du théorème de Pythagore."),
        }),
        new ChapterData(SchoolLevel.Quatrieme, 8, "Statistiques et probabilités", new[]
        {
            new NotionData("4e.stats.moyenne", "Calculer une moyenne pondérée"),
            new NotionData("4e.stats.mediane", "Déterminer une médiane"),
            new NotionData("4e.probas.calculer", "Calculer une probabilité", "Situations d'équiprobabilité."),
        }),

        // ---------- 3ème ----------
        new ChapterData(SchoolLevel.Troisieme, 1, "Arithmétique", new[]
        {
            new NotionData("3e.arithmetique.premiers", "Reconnaître un nombre premier", "Diviseurs, multiples et nombres premiers inférieurs à 100."),
            new NotionData("3e.arithmetique.decomposition", "Décomposer en produit de facteurs premiers"),
            new NotionData("3e.arithmetique.irreductible", "Rendre une fraction irréductible", "Simplifier à l'aide de la décomposition en facteurs premiers."),
        }),
        new ChapterData(SchoolLevel.Troisieme, 2, "Calcul littéral et identités", new[]
        {
            new NotionData("3e.litteral.identite", "Développer (a + b)(a − b)", "Identité (a + b)(a − b) = a² − b²."),
            new NotionData("3e.litteral.factoriser", "Factoriser une expression", "Facteur commun ou différence de deux carrés."),
            new NotionData("3e.litteral.demontrer", "Démontrer avec le calcul littéral", "Prouver une propriété générale sur les nombres."),
        }),
        new ChapterData(SchoolLevel.Troisieme, 3, "Équations et inéquations", new[]
        {
            new NotionData("3e.equations.produit", "Résoudre une équation produit nul", "Un produit est nul si et seulement si l'un de ses facteurs est nul."),
            new NotionData("3e.equations.carre", "Résoudre une équation x² = a"),
            new NotionData("3e.equations.inequation", "Résoudre une inéquation du premier degré"),
        }),
        new ChapterData(SchoolLevel.Troisieme, 4, "Fonctions", new[]
        {
            new NotionData("3e.fonctions.image", "Image et antécédent", "Notation f(x), lecture graphique et tableau de valeurs."),
            new NotionData("3e.fonctions.lineaire", "Fonctions linéaires", "f(x) = ax, lien avec la proportionnalité."),
            new NotionData("3e.fonctions.affine", "Fonctions affines", "f(x) = ax + b, coefficient directeur et ordonnée à l'origine."),
        }),
        new ChapterData(SchoolLevel.Troisieme, 5, "Théorème de Thalès", new[]
        {
            new NotionData("3e.thales.longueur", "Calculer une longueur avec le théorème de Thalès", "Configurations des triangles emboîtés et en papillon."),
            new NotionData("3e.thales.reciproque", "Démontrer que deux droites sont parallèles", "Réciproque du théorème de Thalès."),
        }),
        new ChapterData(SchoolLevel.Troisieme, 6, "Trigonométrie", new[]
        {
            new NotionData("3e.trigo.longueur", "Calculer une longueur avec cosinus, sinus ou tangente"),
            new NotionData("3e.trigo.angle", "Calculer un angle dans un triangle rectangle"),
        }),
        new ChapterData(SchoolLevel.Troisieme, 7, "Transformations et triangles semblables", new[]
        {
            new NotionData("3e.transformations.homothetie", "Construire l'image d'une figure par une homothétie"),
            new NotionData("3e.transformations.semblables", "Reconnaître des triangles semblables", "Angles égaux deux à deux ou longueurs proportionnelles."),
        }),
        new ChapterData(SchoolLevel.Troisieme, 8, "Probabilités et statistiques", new[]
        {
            new NotionData("3e.probas.deux-epreuves", "Probabilités d'une expérience à deux épreuves", "Arbre ou tableau à double entrée."),
            new NotionData("3e.stats.etendue", "Comparer des séries avec l'étendue et la médiane"),
        }),

        // ---------- 2nde (programme 2019) ----------
        new ChapterData(SchoolLevel.Seconde, 1, "Vecteurs du plan", new[]
        {
            new NotionData("2nde.vecteurs.translation", "Vecteur et translation", "Vecteur associé à une translation, vecteurs égaux."),
            new NotionData("2nde.vecteurs.somme", "Somme de vecteurs et relation de Chasles"),
            new NotionData("2nde.vecteurs.coordonnees", "Coordonnées d'un vecteur dans un repère"),
            new NotionData("2nde.vecteurs.colinearite", "Colinéarité de deux vecteurs", "Déterminant de deux vecteurs, points alignés, droites parallèles."),
        }),
        new ChapterData(SchoolLevel.Seconde, 2, "Géométrie repérée", new[]
        {
            new NotionData("2nde.reperee.distance", "Distance entre deux points dans un repère orthonormé"),
            new NotionData("2nde.reperee.milieu", "Coordonnées du milieu d'un segment"),
            new NotionData("2nde.reperee.droites", "Équations de droites", "Équation réduite y = mx + p et équation cartésienne."),
        }),
        new ChapterData(SchoolLevel.Seconde, 3, "Fonctions de référence", new[]
        {
            new NotionData("2nde.fonctions.carre", "Fonction carré", "Courbe, variations, résolution de x² = k."),
            new NotionData("2nde.fonctions.inverse", "Fonction inverse"),
            new NotionData("2nde.fonctions.racine", "Fonction racine carrée"),
        }),
        new ChapterData(SchoolLevel.Seconde, 4, "Équations et inéquations", new[]
        {
            new NotionData("2nde.equations.graphique", "Résoudre graphiquement f(x) = k et f(x) < k"),
            new NotionData("2nde.equations.signe", "Tableau de signes d'un produit ou d'un quotient"),
        }),

        // ---------- 1ère, spécialité mathématiques ----------
        new ChapterData(SchoolLevel.Premiere, 1, "Second degré", new[]
        {
            new NotionData("1ere.second-degre.canonique", "Forme canonique d'un trinôme"),
            new NotionData("1ere.second-degre.discriminant", "Discriminant et racines d'un trinôme"),
            new NotionData("1ere.second-degre.signe", "Signe d'un trinôme du second degré"),
        }),
        new ChapterData(SchoolLevel.Premiere, 2, "Trigonométrie", new[]
        {
            new NotionData("1ere.trigo.radian", "Cercle trigonométrique et radian", "Enroulement de la droite des réels sur le cercle."),
            new NotionData("1ere.trigo.cos-sin", "Cosinus et sinus d'un nombre réel"),
            new NotionData("1ere.trigo.remarquables", "Valeurs remarquables de cosinus et sinus"),
        }),
        new ChapterData(SchoolLevel.Premiere, 3, "Dérivation", new[]
        {
            new NotionData("1ere.derivation.tangente", "Nombre dérivé et tangente à une courbe"),
            new NotionData("1ere.derivation.usuelles", "Dérivées des fonctions usuelles et opérations"),
            new NotionData("1ere.derivation.variations", "Étudier les variations d'une fonction avec sa dérivée"),
        }),
        new ChapterData(SchoolLevel.Premiere, 4, "Produit scalaire", new[]
        {
            new NotionData("1ere.produit-scalaire.definition", "Produit scalaire de deux vecteurs", "Définition avec le cosinus et projeté orthogonal."),
            new NotionData("1ere.produit-scalaire.coordonnees", "Produit scalaire en repère orthonormé et orthogonalité"),
        }),
        new ChapterData(SchoolLevel.Premiere, 5, "Suites numériques", new[]
        {
            new NotionData("1ere.suites.arithmetiques", "Suites arithmétiques"),
            new NotionData("1ere.suites.geometriques", "Suites géométriques"),
        }),

        // ---------- Terminale, spécialité et mathématiques expertes ----------
        new ChapterData(SchoolLevel.Terminale, 1, "Limites et continuité", new[]
        {
            new NotionData("tle.limites.fonctions", "Limites de fonctions"),
            new NotionData("tle.limites.tvi", "Continuité et théorème des valeurs intermédiaires"),
        }),
        new ChapterData(SchoolLevel.Terminale, 2, "Fonction logarithme népérien", new[]
        {
            new NotionData("tle.ln.fonction", "La fonction ln", "Définition comme réciproque de exp, courbe, variations."),
            new NotionData("tle.ln.proprietes", "Propriétés algébriques du logarithme"),
        }),
        new ChapterData(SchoolLevel.Terminale, 3, "Nombres complexes (maths expertes)", new[]
        {
            new NotionData("tle.complexes.algebrique", "Forme algébrique d'un nombre complexe", "z = a + ib, conjugué, opérations."),
            new NotionData("tle.complexes.plan", "Représentation dans le plan complexe", "Image d'un nombre complexe, affixe d'un point et d'un vecteur."),
            new NotionData("tle.complexes.module-argument", "Module et argument d'un nombre complexe"),
            new NotionData("tle.complexes.trigonometrique", "Forme trigonométrique d'un nombre complexe", "z = r(cos θ + i sin θ)."),
            new NotionData("tle.complexes.exponentielle", "Forme exponentielle d'un nombre complexe", "z = r e^{iθ}, formules d'Euler et de Moivre."),
        }),
        new ChapterData(SchoolLevel.Terminale, 4, "Primitives et intégrales", new[]
        {
            new NotionData("tle.integrales.primitives", "Primitives des fonctions usuelles"),
            new NotionData("tle.integrales.aire", "Intégrale et aire sous une courbe"),
        }),
    };

    public static readonly IReadOnlyList<PrerequisiteData> Prerequisites = MathsPrerequisites().Concat(CollegePrerequisites()).Concat(MorePrerequisites())
        .Concat(GraphPrerequisites()).Distinct().ToList();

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
