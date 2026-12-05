using System.Globalization;
using System.Text;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>A previous course of the student, with what happened in it.</summary>
public sealed record PastCourse(Conversation Conversation, IReadOnlyList<Exercise> Exercises);

/// <summary>
/// What the tutor remembers of the student's previous courses: his own summary when he made one, otherwise the facts
/// (exercises, successes, kinds of mistakes and the notions they point to), and the next session of his study plan.
/// </summary>
public static class CourseMemory
{
    public const int CoursesRemembered = 5;

    public static string Describe(IReadOnlyList<PastCourse> courses, StudyPlanItem? nextSession, DateTime now)
    {
        if (courses.Count == 0 && nextSession is null)
            return "";

        var sb = new StringBuilder();
        if (courses.Count > 0)
        {
            sb.Append("\n\n**Mémoire des séances précédentes** (de la plus récente à la plus ancienne) :\n");
            foreach (var course in courses)
            {
                var c = course.Conversation;
                sb.Append("- ").Append(When(c.UpdatedAt, now));
                sb.Append(c.Title is { } name ? $" — « {name} »" : c.Notion is null ? " — sans notion fixée" : $" — « {c.Notion.Title} »");
                if (c.Title is not null && c.Notion is not null)
                    sb.Append($" (notion « {c.Notion.Title} »)");
                sb.Append(" : ").Append(Facts(course.Exercises));
                if (!string.IsNullOrWhiteSpace(c.Summary))
                    sb.Append(" Ton bilan : ").Append(c.Summary.ReplaceLineEndings(" "));
                sb.Append('\n');
            }
            sb.Append("""
                Au début de la séance, après le bonjour, rappelle en une phrase la dernière séance et ce qui bloquait, et propose soit de reprendre ce point 5 minutes avant d'avancer (par exemple : « La dernière fois tu bloquais sur l'argument, on reprend 5 minutes avant d'avancer ? »), soit de lui faire un résumé de la séance passée. S'il veut le résumé, fais-le en trois à cinq phrases (ce qu'on a vu, ce qu'il a réussi, ce qui reste à revoir), avec une formule au tableau si elle aide. S'il veut autre chose, suis-le.
                """);
            sb.Append("""

                **Suivi personnalisé.** Tu es son prof particulier : tu connais son histoire et tu t'en sers à bon escient. Quand tu expliques une notion ou qu'il bloque, regarde si une séance précédente a vu une notion liée (un prérequis, le même chapitre, la même méthode) : celles ci-dessus, ou les plus anciennes avec chercher_seances. Appuie-toi alors sur ce qu'il a déjà vu (« Tu te souviens, mardi on avait partagé une pizza en 4 : c'est la même idée ici »), reprends ses exemples, ses formules et les erreurs qu'il avait faites, pour les éviter cette fois. Seulement quand ça l'aide à comprendre : ne récite pas l'historique.
                """);
        }
        if (nextSession is not null)
            sb.Append($"\nProchaine séance de son plan d'étude : « {nextSession.Notion.Title} » (semaine {nextSession.Week}) — {nextSession.Reason} Propose-la s'il ne sait pas quoi travailler.");
        return sb.ToString();
    }

    /// <summary>The facts of one course, in one sentence; the statement of an unfinished exercise only for the tutor.</summary>
    public static string Facts(IReadOnlyList<Exercise> exercises, bool withOpenExercise = true)
    {
        if (exercises.Count == 0)
            return "pas d'exercice fait.";
        var unfinished = exercises.Count(e => e.Result is null);
        var succeeded = exercises.Count(e => e.Result is { Succeeded: true });
        var attempts = exercises.SelectMany(e => e.Attempts).ToList();
        var calculation = attempts.Count(a => a.ErrorKind == AttemptErrorKind.Calculation);
        var difficulties = attempts.Where(a => a.DifficultyNotion is not null)
            .GroupBy(a => a.DifficultyNotion!.Title)
            .Select(g => $"« {g.Key} »")
            .ToList();
        var hints = exercises.Sum(e => e.Hints.Count);

        var sb = new StringBuilder($"{exercises.Count} exercice(s), {succeeded} réussi(s)");
        if (hints > 0) sb.Append($", {hints} indice(s)");
        if (calculation > 0) sb.Append($", {calculation} erreur(s) de calcul");
        if (difficulties.Count > 0) sb.Append($" ; il bloquait sur {string.Join(", ", difficulties)}");
        if (!withOpenExercise && unfinished > 0) sb.Append($" ; {unfinished} exercice(s) à terminer");
        var open = exercises.FirstOrDefault(e => e.Result is null);
        if (open is not null && withOpenExercise) sb.Append($" ; exercice non terminé : {Shorten(open.Statement, 120)}");
        return sb.Append('.').ToString();
    }

    private static string When(DateTime date, DateTime now)
    {
        var days = (now.Date - date.Date).Days;
        var label = days switch { 0 => "aujourd'hui", 1 => "hier", < 7 => $"il y a {days} jours", _ => $"le {date:dd/MM}" };
        return label;
    }

    private static string Shorten(string text, int max)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length <= max ? line : line[..max] + "…";
    }
}
