using System.Text.Json;
using System.Text.Json.Nodes;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CoursePlans;

/// <summary>A change refused by the plan's rules (unknown step, step already done…), with a message for the tutor or the page.</summary>
public sealed class PlanRuleException : Exception
{
    public PlanRuleException(string message) : base(message) { }
}

public sealed record PlanStepDto(
    string Id, string Type, string Titre, Guid? NotionId, string Raison, string Statut, string? Resultat, bool Ajoutee);

/// <summary>A plan as the page shows it (French keys, like the tutor's tools).</summary>
/// <param name="Type">notion, exercice, entrainement or revision.</param>
/// <param name="Echeance">For a revision: the day of the test.</param>
public sealed record CoursePlanDto(Guid Id, string Type, string Titre, string? Enonce, IReadOnlyList<PlanStepDto> Etapes, DateOnly? Echeance = null);

/// <summary>
/// How a plan changes: steps are done, skipped, added, or the student goes back to one. One step at most is in
/// progress; when it ends, the next one to do starts. Pure, so the rules are the same for the tutor and the page.
/// </summary>
public static class CoursePlanRules
{
    public const int MaxSteps = 15;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static CoursePlan Create(GeneratedPlan generated, Guid userId, Guid conversationId, Guid? notionId, string? statement, DateTime now)
    {
        var plan = new CoursePlan
        {
            UserId = userId,
            ConversationId = conversationId,
            Type = generated.Type,
            Title = Clip(generated.Title, 200),
            NotionId = notionId,
            ExerciseStatement = statement,
            Status = CoursePlanStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var order = 0;
        foreach (var step in generated.Steps.Take(MaxSteps))
        {
            order++;
            plan.Steps.Add(new CoursePlanStep
            {
                Key = $"e{order}",
                Order = order,
                Kind = step.Kind,
                Title = Clip(step.Title, 200),
                NotionId = step.NotionId,
                Reason = Clip(step.Reason, 300),
                Status = order == 1 ? PlanStepStatus.InProgress : PlanStepStatus.ToDo,
            });
        }
        return plan;
    }

    /// <summary>
    /// A plan left unfinished in an earlier course, taken up in this one: its steps not done yet, in the same order.
    /// The old plan is closed, so it is not offered again.
    /// </summary>
    public static CoursePlan Resume(CoursePlan old, Guid conversationId, DateTime now)
    {
        var remaining = Ordered(old).Where(s => s.Status is PlanStepStatus.ToDo or PlanStepStatus.InProgress)
            .Select(s => new PlannedStep(s.Kind, s.Title, s.NotionId, s.Reason)).ToList();
        if (remaining.Count == 0)
            throw new PlanRuleException("ce plan est déjà terminé : crée un nouveau plan.");
        var plan = Create(new GeneratedPlan(old.Type, old.Title, remaining), old.UserId, conversationId, old.NotionId, old.ExerciseStatement, now);
        plan.DueDate = old.DueDate;
        old.Status = CoursePlanStatus.Done;
        old.UpdatedAt = now;
        return plan;
    }

    public static IReadOnlyList<CoursePlanStep> Ordered(CoursePlan plan) => plan.Steps.OrderBy(s => s.Order).ToList();

    public static CoursePlanStep? Current(CoursePlan plan) => Ordered(plan).FirstOrDefault(s => s.Status == PlanStepStatus.InProgress);

    public static CoursePlanStep Find(CoursePlan plan, string key) =>
        plan.Steps.FirstOrDefault(s => s.Key == key.Trim())
        ?? throw new PlanRuleException($"l'étape « {key} » n'existe pas dans le plan (étapes : {string.Join(", ", Ordered(plan).Select(s => s.Key))}).");

    /// <summary>
    /// Inserts a step at a 1-based position (clamped); without position, just after the current step. A step added
    /// before the current one becomes the current one: the student needs it now.
    /// </summary>
    public static CoursePlanStep AddStep(CoursePlan plan, int? position, string kind, string title, Guid? notionId, string reason, DateTime now)
    {
        if (!PlanStepKinds.All.Contains(kind))
            throw new PlanRuleException($"le type d'étape « {kind} » n'existe pas ({string.Join(", ", PlanStepKinds.All)}).");
        if (plan.Steps.Count >= MaxSteps)
            throw new PlanRuleException($"le plan a déjà {MaxSteps} étapes : saute ou termine des étapes avant d'en ajouter.");

        var steps = Ordered(plan).ToList();
        var current = steps.FindIndex(s => s.Status == PlanStepStatus.InProgress);
        var index = position is { } p ? Math.Clamp(p - 1, 0, steps.Count) : current >= 0 ? current + 1 : steps.Count;

        var step = new CoursePlanStep
        {
            Key = NextKey(plan),
            Kind = kind,
            Title = Clip(title, 200),
            NotionId = notionId,
            Reason = Clip(reason, 300),
            Status = PlanStepStatus.ToDo,
            AddedDuringSession = true,
        };
        steps.Insert(index, step);
        for (var i = 0; i < steps.Count; i++)
            steps[i].Order = i + 1;
        plan.Steps.Add(step);

        // Before (or instead of) the current step: it is the one to do now.
        if (current < 0 || index <= current)
        {
            foreach (var s in steps.Where(s => s.Status == PlanStepStatus.InProgress))
                s.Status = PlanStepStatus.ToDo;
            step.Status = PlanStepStatus.InProgress;
            plan.Status = CoursePlanStatus.Active;
        }
        Touch(plan, now);
        return step;
    }

    public static CoursePlanStep Skip(CoursePlan plan, string key, string? reason, DateTime now)
    {
        var step = Find(plan, key);
        if (step.Status is PlanStepStatus.Done or PlanStepStatus.Skipped)
            throw new PlanRuleException($"l'étape « {step.Title} » est déjà {(step.Status == PlanStepStatus.Done ? "faite" : "sautée")}.");
        var wasCurrent = step.Status == PlanStepStatus.InProgress;
        step.Status = PlanStepStatus.Skipped;
        step.Result = reason is null ? null : Clip(reason, 300);
        if (wasCurrent)
            StartNext(plan);
        Touch(plan, now);
        return step;
    }

    public static CoursePlanStep Complete(CoursePlan plan, string key, string? result, DateTime now)
    {
        var step = Find(plan, key);
        if (step.Status == PlanStepStatus.Done)
            throw new PlanRuleException($"l'étape « {step.Title} » est déjà faite.");
        var wasCurrent = step.Status == PlanStepStatus.InProgress;
        step.Status = PlanStepStatus.Done;
        step.Result = result;
        if (wasCurrent || Current(plan) is null)
            StartNext(plan);
        Touch(plan, now);
        return step;
    }

    /// <summary>The student goes back to a step (done or skipped): it becomes the current one; the rest stays as it is.</summary>
    public static CoursePlanStep GoTo(CoursePlan plan, string key, DateTime now)
    {
        var step = Find(plan, key);
        foreach (var s in plan.Steps.Where(s => s.Status == PlanStepStatus.InProgress))
            s.Status = PlanStepStatus.ToDo;
        step.Status = PlanStepStatus.InProgress;
        step.Result = null;
        if (plan.Status == CoursePlanStatus.Done)
            plan.Status = CoursePlanStatus.Active;
        Touch(plan, now);
        return step;
    }

    /// <summary>The next step to do starts; when there is none left, the plan is done.</summary>
    private static void StartNext(CoursePlan plan)
    {
        var next = Ordered(plan).FirstOrDefault(s => s.Status == PlanStepStatus.ToDo);
        if (next is not null)
            next.Status = PlanStepStatus.InProgress;
        else if (plan.Steps.All(s => s.Status is PlanStepStatus.Done or PlanStepStatus.Skipped))
            plan.Status = CoursePlanStatus.Done;
    }

    public static string NextKey(CoursePlan plan) =>
        $"e{plan.Steps.Select(s => int.TryParse(s.Key.TrimStart('e'), out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1}";

    public static CoursePlanDto ToDto(CoursePlan plan) => new(
        plan.Id,
        PlanStepKinds.TypeName(plan.Type),
        plan.Title,
        plan.ExerciseStatement,
        Ordered(plan).Select(s => new PlanStepDto(
            s.Key, s.Kind, s.Title, s.NotionId, s.Reason, PlanStepKinds.StatusName(s.Status), s.Result, s.AddedDuringSession)).ToList(),
        plan.DueDate);

    /// <summary>The page's event: the whole plan, and what just changed (created, added, skipped, done, replaced, goto).</summary>
    public static JsonObject Event(CoursePlan? plan, string change, string? stepKey = null) => new()
    {
        ["type"] = "plan",
        ["changement"] = change,
        ["etape"] = stepKey,
        ["plan"] = plan is null ? null : JsonSerializer.SerializeToNode(ToDto(plan), Json),
    };

    /// <summary>The plan in a few lines, for the tutor's prompt: what was done and what comes next.</summary>
    public static string Describe(CoursePlan plan)
    {
        var lines = new List<string> { $"**Plan de la séance** ({PlanStepKinds.TypeName(plan.Type)} : « {plan.Title} ») :" };
        foreach (var s in Ordered(plan))
        {
            var mark = s.Status switch
            {
                PlanStepStatus.Done => "[faite]",
                PlanStepStatus.Skipped => "[sautée]",
                PlanStepStatus.InProgress => "[EN COURS]",
                _ => "[à faire]",
            };
            lines.Add($"- {s.Key} {mark} {s.Kind} — {s.Title} ({s.Reason}){(s.Result is null ? "" : $" → {s.Result}")}");
        }
        if (plan.DueDate is { } due)
            lines.Add($"Contrôle le {due.ToString("dddd d MMMM", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))}.");
        if (plan.ExerciseStatement is { } statement)
            lines.Add($"Énoncé de l'exercice : {statement.ReplaceLineEndings(" ")}");
        lines.Add(Current(plan) is { } current
            ? $"Travaille l'étape en cours ({current.Key}) ; quand elle est finie, appelle terminer_etape."
            : "Toutes les étapes sont faites : fais le bilan, ou propose la suite.");
        return string.Join('\n', lines);
    }

    private static void Touch(CoursePlan plan, DateTime now) => plan.UpdatedAt = now;

    private static string Clip(string text, int max)
    {
        var t = text.Trim();
        return t.Length <= max ? t : t[..max];
    }
}
