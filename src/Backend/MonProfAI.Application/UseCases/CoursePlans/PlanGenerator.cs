using System.Globalization;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CoursePlans;

/// <summary>A notion as the generator sees it: its title and the student's mastery (null when never worked).</summary>
public sealed record PlanNotion(Guid Id, string Title, double? Mastery);

/// <summary>A notion on which the student recently made method errors.</summary>
public sealed record MethodDifficulty(PlanNotion Notion, int Errors);

/// <summary>What the plan is built from: what the student came to do and his profile.</summary>
/// <param name="Target">The notion aimed at (for an exercise, the notion of the exercise when known).</param>
/// <param name="Prerequisites">The target's prerequisites, with the student's mastery.</param>
/// <param name="Chapter">For a revision: the notions of the chapter to revise, with the student's mastery.</param>
/// <param name="Difficulties">Recent method errors, most recent first.</param>
/// <param name="Topic">Without a notion of the programme: what the course is about (a chapter of the student's, his teacher's course).</param>
public sealed record PlanRequest(
    CoursePlanType Type,
    PlanNotion? Target,
    IReadOnlyList<PlanNotion> Prerequisites,
    IReadOnlyList<MethodDifficulty> Difficulties,
    string? ChapterTitle = null,
    IReadOnlyList<PlanNotion>? Chapter = null,
    string? ExerciseStatement = null,
    string? Topic = null);

/// <summary>A step of a generated plan, before it is saved.</summary>
public sealed record PlannedStep(string Kind, string Title, Guid? NotionId, string Reason);

public sealed record GeneratedPlan(CoursePlanType Type, string Title, IReadOnlyList<PlannedStep> Steps);

/// <summary>
/// Builds the plan of a session from what the student came to do and his profile. Pure and tested: two students
/// asking for the same notion get different plans when their mastery, prerequisites or mistakes differ. Each step
/// carries a short reason, shown to the student.
/// </summary>
public static class PlanGenerator
{
    public const double Fragile = 0.4;
    public const double Mastered = 0.75;
    /// <summary>Method errors on a notion from which it gets its own reminder.</summary>
    public const int ErrorsForReminder = 2;
    public const int MaxReminders = 2;
    public const int MaxRevisionNotions = 4;

    public static GeneratedPlan Generate(PlanRequest request) => request.Type switch
    {
        CoursePlanType.Notion => LearnNotion(request),
        CoursePlanType.Exercise => SolveExercise(request),
        CoursePlanType.Practice => Practice(request),
        CoursePlanType.Revision => Revise(request),
        _ => throw new ArgumentOutOfRangeException(nameof(request)),
    };

    public static string Percent(double score) => $"{Math.Round(score * 100).ToString(CultureInfo.InvariantCulture)} %";

    private static GeneratedPlan LearnNotion(PlanRequest r)
    {
        if (r.Target is null && r.Topic is { } topic)
            return LearnTopic(topic);
        var target = r.Target ?? throw new ArgumentException("A notion plan needs a notion.", nameof(r));
        var m = target.Mastery;
        var steps = new List<PlannedStep>();

        // Mastered: no diagnostic and no lesson, straight to exercises that go further.
        if (m is null or < Mastered)
            steps.Add(new(PlanStepKinds.Diagnostic, "Mini-diagnostic", target.Id, m is null
                ? "Notion jamais travaillée : on regarde ce que tu sais déjà"
                : $"Maîtrise à {Percent(m.Value)} : on vérifie les bases avant d'avancer"));

        steps.AddRange(Reminders(target, r.Prerequisites, r.Difficulties));

        if (m is null or < Fragile)
        {
            steps.Add(new(PlanStepKinds.Lesson, $"Cours : {target.Title}", target.Id,
                m is null ? "Nouvelle notion : on part de l'idée clé" : $"Maîtrise à {Percent(m.Value)} : on reprend depuis le début"));
            steps.Add(new(PlanStepKinds.Example, "Exemple guidé", target.Id, "On le fait ensemble avant que tu essaies"));
            steps.Add(new(PlanStepKinds.GuidedExercise, "Exercice guidé", target.Id, "Une application directe, pas à pas"));
        }
        else if (m < Mastered)
        {
            steps.Add(new(PlanStepKinds.Lesson, "Cours : les points qui coincent", target.Id,
                $"Maîtrise à {Percent(m.Value)} : on reprend seulement ce qui n'est pas encore solide"));
            steps.Add(new(PlanStepKinds.GuidedExercise, "Exercices guidés", target.Id, "Deux exercices pour consolider"));
        }
        else
        {
            steps.Add(new(PlanStepKinds.GuidedExercise, "Exercices d'approfondissement", target.Id,
                $"Maîtrise à {Percent(m.Value)} : on saute le cours, place aux exercices qui combinent"));
        }

        steps.Add(new(PlanStepKinds.Flashcards, "Flashcards", target.Id, "Pour retenir l'essentiel et le revoir dans quelques jours"));
        return new GeneratedPlan(CoursePlanType.Notion, target.Title, steps);
    }

    /// <summary>A course outside the programme's notions, built on the teacher's course: no mastery to start from.</summary>
    private static GeneratedPlan LearnTopic(string topic) => new(CoursePlanType.Notion, topic, new List<PlannedStep>
    {
        new(PlanStepKinds.Diagnostic, "Mini-diagnostic", null, "On regarde ce que tu sais déjà"),
        new(PlanStepKinds.Lesson, $"Cours : {topic}", null, "En suivant le cours de ton professeur"),
        new(PlanStepKinds.Example, "Exemple guidé", null, "On le fait ensemble avant que tu essaies"),
        new(PlanStepKinds.GuidedExercise, "Exercices guidés", null, "Comme ceux de ton cours, pas à pas"),
        new(PlanStepKinds.Summary, "Bilan", null, "Ce qui est acquis, ce qui reste à revoir"),
    });

    private static GeneratedPlan SolveExercise(PlanRequest r)
    {
        var steps = new List<PlannedStep>();
        if (r.Target is { Mastery: < Fragile } fragile)
            steps.Add(new(PlanStepKinds.Reminder, $"Rappel : {fragile.Title}", fragile.Id,
                $"Maîtrise à {Percent(fragile.Mastery!.Value)} : un rappel rapide avant de te lancer"));
        steps.AddRange(Reminders(r.Target, r.Prerequisites, r.Difficulties).Take(1));

        var id = r.Target?.Id;
        steps.Add(new(PlanStepKinds.Understand, "Comprendre l'énoncé", id, "Ce qu'on te donne, ce qu'on te demande"));
        steps.Add(new(PlanStepKinds.Method, "Trouver la méthode", id, "Choisir l'outil avant de calculer"));
        steps.Add(new(PlanStepKinds.GuidedSteps, "Résoudre pas à pas", id, "Tu avances, Paul vérifie chaque étape"));
        steps.Add(new(PlanStepKinds.Check, "Vérifier le résultat", id, "Un contrôle rapide pour ne pas perdre de points"));
        steps.Add(new(PlanStepKinds.TwinExercise, "Exercice jumeau", id, "Le même type d'exercice, seul, pour vérifier que c'est acquis"));
        return new GeneratedPlan(CoursePlanType.Exercise, r.Target is { } t ? $"Exercice · {t.Title}" : "Résoudre un exercice", steps);
    }

    private static GeneratedPlan Practice(PlanRequest r)
    {
        var m = r.Target?.Mastery;
        // Start a little below the student's level and climb: confidence first, then the level of a test.
        string[] levels = m switch
        {
            null or < Fragile => ["facile", "facile", "moyen"],
            < Mastered => ["facile", "moyen", "moyen", "difficile"],
            _ => ["moyen", "difficile", "difficile", "défi"],
        };
        string[] reasons = ["Pour démarrer en confiance", "Un cran plus difficile", "Niveau contrôle", "Pour aller plus loin"];
        var steps = new List<PlannedStep>();
        for (var i = 0; i < levels.Length; i++)
        {
            var reason = i == 0 && m is { } score ? $"Maîtrise à {Percent(score)} : on commence au niveau {levels[0]}" : reasons[Math.Min(i, reasons.Length - 1)];
            steps.Add(new(PlanStepKinds.Series, $"Exercice {i + 1} · {levels[i]}", r.Target?.Id, reason));
        }
        steps.Add(new(PlanStepKinds.Summary, "Bilan de la série", r.Target?.Id, "Ce qui est acquis, ce qui reste à revoir"));
        return new GeneratedPlan(CoursePlanType.Practice, r.Target is { } t ? $"Entraînement · {t.Title}" : "Entraînement", steps);
    }

    private static GeneratedPlan Revise(PlanRequest r)
    {
        var chapter = r.Chapter is { Count: > 0 } c ? c : r.Target is { } t ? new[] { t } : Array.Empty<PlanNotion>();
        var title = r.ChapterTitle ?? r.Target?.Title ?? r.Topic ?? "le contrôle";
        var steps = new List<PlannedStep>
        {
            new(PlanStepKinds.Diagnostic, "Diagnostic du chapitre", r.Target?.Id,
                "Quelques questions pour repérer ce qui est solide et ce qui est fragile"),
        };

        // The weakest first; a notion never worked comes after the known fragile ones.
        var toReview = chapter
            .Where(n => n.Mastery is null or < Mastered)
            .OrderBy(n => n.Mastery ?? 0.5)
            .Take(MaxRevisionNotions);
        foreach (var n in toReview)
            steps.Add(new(PlanStepKinds.Review, $"Reprise : {n.Title}", n.Id,
                n.Mastery is { } s ? $"Maîtrise à {Percent(s)}" : "Jamais travaillée : à voir avant le contrôle"));

        steps.Add(new(PlanStepKinds.MockTest, "Sujet type en conditions réelles", r.Target?.Id, "Chronométré, comme le jour du contrôle"));
        return new GeneratedPlan(CoursePlanType.Revision, $"Réviser · {title}", steps);
    }

    /// <summary>Reminders before the lesson: fragile prerequisites, then notions with repeated method errors.</summary>
    private static IEnumerable<PlannedStep> Reminders(PlanNotion? target, IReadOnlyList<PlanNotion> prerequisites, IReadOnlyList<MethodDifficulty> difficulties)
    {
        var added = new HashSet<Guid>();
        var steps = new List<PlannedStep>();
        foreach (var p in prerequisites.Where(p => p.Mastery is < Fragile).OrderBy(p => p.Mastery))
        {
            if (steps.Count >= MaxReminders || !added.Add(p.Id))
                continue;
            steps.Add(new(PlanStepKinds.Reminder, $"Rappel : {p.Title}", p.Id, $"Prérequis fragile : maîtrise à {Percent(p.Mastery!.Value)}"));
        }

        var related = prerequisites.Select(p => p.Id).Append(target?.Id ?? Guid.Empty).ToHashSet();
        foreach (var d in difficulties.Where(d => d.Errors >= ErrorsForReminder && related.Contains(d.Notion.Id)))
        {
            if (steps.Count >= MaxReminders || !added.Add(d.Notion.Id))
                continue;
            steps.Add(new(PlanStepKinds.Reminder, $"Rappel : {d.Notion.Title}", d.Notion.Id,
                $"Tu as fait {d.Errors} erreurs de méthode sur « {d.Notion.Title} »"));
        }
        return steps;
    }
}
