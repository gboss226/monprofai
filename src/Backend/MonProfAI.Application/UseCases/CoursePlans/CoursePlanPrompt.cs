using System.Text;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CoursePlans;

/// <summary>What the tutor is told about the plan for one answer: the current plan, a plan to take up, the intent.</summary>
public static class CoursePlanPrompt
{
    /// <summary>Messages the page sends by itself (« [Chrono] … », « [Page] … »): not the student's words.</summary>
    public static bool IsAutomatic(string? message) => message?.TrimStart() is { } m && (m.StartsWith("[Chrono]") || m.StartsWith("[Page]"));

    /// <param name="current">The plan of this course (active or done), if any.</param>
    /// <param name="unfinished">A plan left unfinished in an earlier course, offered when this course has none.</param>
    /// <param name="intent">The intent of the student's last message; null for a message sent by the page.</param>
    /// <param name="now">Today, to turn « jeudi » into the date of the test.</param>
    public static string Describe(CoursePlan? current, CoursePlan? unfinished, DetectedIntent? intent, DateTime? now = null)
    {
        var sb = new StringBuilder();
        if (current is not null)
        {
            sb.Append(CoursePlanRules.Describe(current));
            if (current.Status == CoursePlanStatus.Done && intent is { Intent: not (StudentIntent.None or StudentIntent.Question) })
                sb.Append("\nLe plan est terminé : si l'élève veut continuer sur autre chose, utilise remplacer_plan.");
        }
        else
        {
            sb.Append("**Pas encore de plan pour cette séance.** Crée-le avec creer_plan dès que l'intention de l'élève est claire.");
            var next = unfinished is null ? null
                : CoursePlanRules.Current(unfinished) ?? CoursePlanRules.Ordered(unfinished).FirstOrDefault(s => s.Status == PlanStepStatus.ToDo);
            if (unfinished is not null && next is not null)
                sb.Append($"\nPlan non terminé d'une séance précédente : « {unfinished.Title} » (plan_id {unfinished.Id}), il reste notamment « {next.Title} ». " +
                          "Si l'élève n'a pas d'idée, propose-lui de le reprendre (creer_plan avec reprendre_plan_id).");
        }

        if (intent is not null && (current is null || current.Status == CoursePlanStatus.Done || intent.ChangesSubject))
        {
            sb.Append('\n').Append(IntentDetector.Describe(intent));
            if (intent.Intent == StudentIntent.Revision && now is { } today)
                sb.Append($" Nous sommes le {today.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} : si tu connais le jour du contrôle, passe sa date dans « echeance » de creer_plan.");
        }
        return sb.ToString();
    }
}
