using System.Text.Json;
using System.Text.Json.Nodes;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Exercises;
using MonProfAI.Application.UseCases.StudyPlans;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Application.UseCases.KnowledgeGraph;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CoursePlans;

/// <summary>
/// The tutor's tools on the plan of the session: create it, add or skip a step, replace it, finish a step. Every change
/// goes through <see cref="CoursePlanRules"/> and is sent to the page as a <c>plan</c> event. Mastery only moves when an
/// assessed step (diagnostic, reminder, lesson, review) ends, by <see cref="DiagnosticRule"/>: the model never sets a
/// score, and exercises already count through their own result.
/// </summary>
public sealed class CoursePlanTools
{
    public const int RecentAttempts = 20;

    private readonly Conversation _conversation;
    private readonly ICoursePlanRepository _plans;
    private readonly INotionRepository _notions;
    private readonly IExerciseRepository _exercises;
    private readonly IConversationRepository _conversations;
    private readonly Func<DateTime> _now;

    public CoursePlanTools(
        Conversation conversation,
        ICoursePlanRepository plans,
        INotionRepository notions,
        IExerciseRepository exercises,
        IConversationRepository conversations,
        Func<DateTime>? now = null)
    {
        _conversation = conversation;
        _plans = plans;
        _notions = notions;
        _exercises = exercises;
        _conversations = conversations;
        _now = now ?? (() => DateTime.UtcNow);
    }

    private const string PlanSchema =
        """
        "intention":{"type":"string","enum":["notion","exercice","entrainement","revision"],"description":"Ce que l'élève est venu faire."},
        "notion_id":{"type":"string","description":"La notion visée (identifiant de chercher_notion ou lire_progression). Obligatoire sauf pour un exercice dont la notion est inconnue. Pour une révision : une notion du chapitre à réviser."},
        "enonce":{"type":"string","description":"Pour un exercice : son énoncé complet, formules en LaTeX entre $...$."},
        "sujet":{"type":"string","description":"Seulement quand aucune notion du programme ne correspond (chapitre noté par l'élève, cours de son professeur hors programme) : le titre du chapitre. notion_id peut alors manquer."},
        "echeance":{"type":"string","description":"Pour une révision : la date du contrôle, au format AAAA-MM-JJ (« jeudi » → la date du jeudi qui vient). Elle s'affiche sur l'accueil de l'élève."},
        "reprendre_plan_id":{"type":"string","description":"Facultatif : l'identifiant d'un plan non terminé d'une séance précédente, pour reprendre ses étapes restantes au lieu d'en générer un nouveau."}
        """;

    public static readonly IReadOnlyList<AiTool> Definitions = new[]
    {
        Tool("creer_plan",
            "Crée le plan de la séance quand l'intention de l'élève est claire (notion, exercice, entrainement ou revision). Le plan est généré à partir de son profil (maîtrise, prérequis, erreurs récentes) et s'affiche en haut de la page ; il fixe aussi la notion du cours. Pas de plan pour une simple question ni quand il ne sait pas encore ce qu'il veut.",
            "{\"type\":\"object\",\"properties\":{" + PlanSchema + "},\"required\":[\"intention\"]}"),
        Tool("ajouter_etape",
            "Ajoute une étape au plan, avec sa raison montrée à l'élève (par exemple un rappel quand il bloque sur un prérequis, ou une étape qu'il demande). Sans position, elle vient juste après l'étape en cours ; une étape placée avant l'étape en cours devient l'étape en cours.",
            """{"type":"object","properties":{"position":{"type":"integer","minimum":1,"description":"Facultatif : sa place dans le plan (1 = première)."},"type":{"type":"string","enum":["diagnostic","rappel","cours","exemple","exercice_guide","comprendre_enonce","methode","etapes_guidees","verification","exercice_jumeau","serie","reprise","sujet_type","flashcards","bilan"]},"titre":{"type":"string","description":"Court : « Rappel : le module »."},"raison":{"type":"string","description":"Une phrase courte pour l'élève : pourquoi cette étape."},"notion_id":{"type":"string","description":"Facultatif : la notion de l'étape."}},"required":["type","titre","raison"]}"""),
        Tool("sauter_etape",
            "Saute une étape du plan, avec la raison montrée à l'élève (« tu as réussi le diagnostic : pas besoin de cours »). Si c'était l'étape en cours, la suivante commence.",
            """{"type":"object","properties":{"etape_id":{"type":"string","description":"L'identifiant de l'étape (e1, e2…)."},"raison":{"type":"string"}},"required":["etape_id","raison"]}"""),
        Tool("terminer_etape",
            "Termine une étape quand elle est vraiment finie, avec ton évaluation : acquis, fragile ou non_acquis. Pour un diagnostic, un rappel, un cours ou une reprise, cette évaluation met à jour la maîtrise de sa notion. L'étape suivante commence.",
            """{"type":"object","properties":{"etape_id":{"type":"string"},"resultat":{"type":"string","enum":["acquis","fragile","non_acquis"]},"commentaire":{"type":"string","description":"Une phrase : ce qui est acquis ou ce qui coince."}},"required":["etape_id","resultat"]}"""),
        Tool("remplacer_plan",
            "Remplace le plan quand l'élève change vraiment d'objectif (autre notion, autre exercice, contrôle à préparer). L'ancien plan est gardé pour une prochaine séance.",
            "{\"type\":\"object\",\"properties\":{" + PlanSchema + ",\"raison\":{\"type\":\"string\",\"description\":\"Pourquoi on change de plan, en une phrase.\"}},\"required\":[\"intention\"]}"),
    };

    public static bool IsPlanTool(string name) => Definitions.Any(t => t.Name == name);

    public async Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken ct)
    {
        try
        {
            return name switch
            {
                "creer_plan" => await CreateAsync(input, replace: false, ct),
                "remplacer_plan" => await CreateAsync(input, replace: true, ct),
                "ajouter_etape" => await AddStepAsync(input, ct),
                "sauter_etape" => await SkipAsync(input, ct),
                "terminer_etape" => await CompleteAsync(input, ct),
                _ => Refuse($"L'outil {name} n'existe pas."),
            };
        }
        catch (PlanRuleException ex)
        {
            return Refuse(ex.Message);
        }
    }

    private async Task<AiToolOutcome> CreateAsync(JsonElement input, bool replace, CancellationToken ct)
    {
        var current = await _plans.GetCurrentAsync(_conversation.Id, _conversation.UserId, ct);
        if (!replace && current is { Status: CoursePlanStatus.Active })
            throw new PlanRuleException("la séance a déjà un plan en cours : modifie-le (ajouter_etape, sauter_etape) ou, si l'élève change d'objectif, utilise remplacer_plan.");
        if (replace && current is null)
            throw new PlanRuleException("il n'y a pas encore de plan : utilise creer_plan.");

        var now = _now();
        CoursePlan plan;
        Notion? notion;
        if (Inputs.OptionalText(input, "reprendre_plan_id", 64) is not null)
        {
            var old = await _plans.GetOwnedAsync(Inputs.Guid(input, "reprendre_plan_id"), _conversation.UserId, ct)
                ?? throw new PlanRuleException("ce plan n'existe pas.");
            plan = CoursePlanRules.Resume(old, _conversation.Id, now);
            notion = plan.NotionId is { } id ? await _notions.GetByIdAsync(id, ct) : null;
        }
        else
        {
            var type = PlanStepKinds.ParseType(Inputs.OptionalText(input, "intention", 20))
                ?? throw new PlanRuleException("« intention » doit valoir notion, exercice, entrainement ou revision.");
            var statement = Inputs.OptionalText(input, "enonce", ExerciseLimits.MaxStatementLength);
            notion = Inputs.OptionalText(input, "notion_id", 64) is null
                ? null
                : await _notions.GetByIdAsync(Inputs.Guid(input, "notion_id"), ct)
                  ?? throw new PlanRuleException("cette notion n'existe pas ; prends un identifiant de chercher_notion ou lire_progression.");
            var topic = Inputs.OptionalText(input, "sujet", 120);
            if (notion is null && type != CoursePlanType.Exercise && topic is null)
                throw new PlanRuleException("« notion_id » manque : trouve la notion avec chercher_notion d'abord (ou, hors programme, passe « sujet »).");
            if (type == CoursePlanType.Exercise && statement is null)
                throw new PlanRuleException("« enonce » manque : recopie l'énoncé de l'exercice.");

            var generated = PlanGenerator.Generate(await BuildRequestAsync(type, notion, statement, ct) with { Topic = notion is null ? topic : null });
            plan = CoursePlanRules.Create(generated, _conversation.UserId, _conversation.Id, notion?.Id, statement, now);
        }

        if (Inputs.OptionalText(input, "echeance", 10) is { } due)
        {
            if (!DateOnly.TryParseExact(due, "yyyy-MM-dd", out var date))
                throw new PlanRuleException("« echeance » doit être une date AAAA-MM-JJ.");
            var today = DateOnly.FromDateTime(now);
            if (date < today || date > today.AddDays(366))
                throw new PlanRuleException($"« echeance » doit être entre aujourd'hui ({today:yyyy-MM-dd}) et dans un an.");
            plan.DueDate = date;
        }

        if (replace && current is not null)
        {
            current.Status = CoursePlanStatus.Replaced;
            current.UpdatedAt = now;
        }
        await _plans.AddAsync(plan, ct); // saves the replaced one too

        if (notion is not null && _conversation.NotionId != notion.Id)
        {
            await _conversations.SetNotionAsync(_conversation.Id, _conversation.UserId, notion.Id, ct);
            _conversation.NotionId = notion.Id;
        }

        var data = CoursePlanRules.Event(plan, replace ? "remplace" : "cree");
        if (notion is not null)
            data["notion"] = new JsonObject { ["notion_id"] = notion.Id.ToString(), ["titre"] = notion.Title, ["chapitre"] = notion.Chapter?.Title };
        return Outcome(
            $"Plan {(replace ? "remplacé (l'ancien est gardé pour une prochaine séance)" : "créé")} et affiché à l'élève.\n{CoursePlanRules.Describe(plan)}\n" +
            "Annonce-le en une ou deux phrases (le type de séance et la première étape), sans relire toutes les étapes.",
            data);
    }

    private async Task<AiToolOutcome> AddStepAsync(JsonElement input, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(ct);
        var notionId = Inputs.OptionalText(input, "notion_id", 64) is null
            ? (Guid?)null
            : (await _notions.GetByIdAsync(Inputs.Guid(input, "notion_id"), ct) ?? throw new PlanRuleException("cette notion n'existe pas.")).Id;
        int? position = input.TryGetProperty("position", out var p) && p.TryGetInt32(out var pos) ? pos : null;

        var step = CoursePlanRules.AddStep(plan, position,
            Inputs.Text(input, "type", 30), Inputs.Text(input, "titre", 200), notionId ?? plan.NotionId,
            Inputs.Text(input, "raison", 300), _now());
        await _plans.SaveAsync(ct);
        return Outcome($"Étape {step.Key} ajoutée.\n{CoursePlanRules.Describe(plan)}", CoursePlanRules.Event(plan, "ajoutee", step.Key));
    }

    private async Task<AiToolOutcome> SkipAsync(JsonElement input, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(ct);
        var step = CoursePlanRules.Skip(plan, Inputs.Text(input, "etape_id", 10), Inputs.Text(input, "raison", 300), _now());
        await _plans.SaveAsync(ct);
        return Outcome($"Étape {step.Key} sautée.\n{CoursePlanRules.Describe(plan)}", CoursePlanRules.Event(plan, "sautee", step.Key));
    }

    private async Task<AiToolOutcome> CompleteAsync(JsonElement input, CancellationToken ct)
    {
        var plan = await ActivePlanAsync(ct);
        var verdict = Inputs.Text(input, "resultat", 20);
        var outcome = verdict switch
        {
            "acquis" => DiagnosticOutcome.Right,
            "fragile" => DiagnosticOutcome.Wrong,
            "non_acquis" => DiagnosticOutcome.DontKnow,
            _ => throw new PlanRuleException("« resultat » doit valoir acquis, fragile ou non_acquis."),
        };
        var comment = Inputs.OptionalText(input, "commentaire", 250);
        var key = Inputs.Text(input, "etape_id", 10);
        var step = CoursePlanRules.Find(plan, key);
        var result = comment is null ? verdict : $"{verdict} : {comment}";

        // Assessed steps move the mastery of their notion, once; exercises already count through their result.
        string mastery = "";
        var data = default(JsonObject);
        if (PlanStepKinds.Assessed.Contains(step.Kind) && step.Status != PlanStepStatus.Done && (step.NotionId ?? plan.NotionId) is { } notionId)
        {
            var before = (await _notions.GetMasteriesAsync(_conversation.UserId, [notionId], ct))
                .TryGetValue(notionId, out var m) ? m.MasteryScore : (double?)null;
            var after = DiagnosticRule.Apply(before, outcome);
            await _notions.SetMasteriesAsync(_conversation.UserId, new Dictionary<Guid, double> { [notionId] = after }, ct);
            mastery = $" Maîtrise de la notion : {(before is { } b ? PlanGenerator.Percent(b) : "jamais travaillée")} → {PlanGenerator.Percent(after)}.";
            data = new JsonObject { ["notion_id"] = notionId.ToString(), ["avant"] = before, ["apres"] = after };
        }

        CoursePlanRules.Complete(plan, key, result, _now());
        await _plans.SaveAsync(ct);
        var ev = CoursePlanRules.Event(plan, "faite", step.Key);
        if (data is not null)
            ev["maitrise"] = data;
        return Outcome($"Étape {step.Key} terminée ({verdict}).{mastery}\n{CoursePlanRules.Describe(plan)}", ev);
    }

    /// <summary>The plan request from the student's profile: mastery, prerequisites, recent method errors, chapter.</summary>
    private async Task<PlanRequest> BuildRequestAsync(CoursePlanType type, Notion? notion, string? statement, CancellationToken ct)
    {
        var masteries = (await _notions.GetAllMasteriesAsync(_conversation.UserId, ct)).ToDictionary(m => m.NotionId, m => m.MasteryScore);
        double? Score(Guid id) => masteries.TryGetValue(id, out var s) ? s : null;
        var all = (await _notions.GetReferentialAsync(ct))
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => { n.Chapter = c; return n; })))
            .ToDictionary(n => n.Id);
        PlanNotion ToPlan(Notion n) => new(n.Id, n.Title, Score(n.Id));

        var prerequisites = notion is null
            ? []
            : notion.Prerequisites.Where(p => all.ContainsKey(p.PrerequisiteNotionId)).Select(p => ToPlan(all[p.PrerequisiteNotionId])).ToList();
        // The gap the trouble comes from may be further back than the direct prerequisites: it gets its reminder too.
        if (notion is not null && all.TryGetValue(notion.Id, out var target) && GapFinder.Find(target, all, masteries) is { } gap
            && prerequisites.All(p => p.Id != gap.Root.Id))
            prerequisites.Insert(0, ToPlan(gap.Root));

        var difficulties = (await _exercises.ListRecentDifficultiesAsync(_conversation.UserId, RecentAttempts, ct))
            .Where(a => a.ErrorKind == AttemptErrorKind.Method && a.DifficultyNotionId is { } id && all.ContainsKey(id))
            .GroupBy(a => a.DifficultyNotionId!.Value)
            .OrderByDescending(g => g.Max(a => a.CreatedAt))
            .Select(g => new MethodDifficulty(ToPlan(all[g.Key]), g.Count()))
            .ToList();

        IReadOnlyList<PlanNotion>? chapter = null;
        string? chapterTitle = null;
        if (type == CoursePlanType.Revision && notion is not null)
        {
            chapterTitle = notion.Chapter?.Title;
            chapter = all.Values.Where(n => n.ChapterId == notion.ChapterId).OrderBy(n => n.Order).Select(ToPlan).ToList();
        }

        return new PlanRequest(type, notion is null ? null : ToPlan(notion), prerequisites, difficulties, chapterTitle, chapter, statement);
    }

    private async Task<CoursePlan> ActivePlanAsync(CancellationToken ct) =>
        await _plans.GetCurrentAsync(_conversation.Id, _conversation.UserId, ct) is { } plan
            ? plan
            : throw new PlanRuleException("il n'y a pas encore de plan : crée-le avec creer_plan.");

    private static AiToolOutcome Outcome(string text, JsonObject data) => new(text, Payload: new CourseEventPayload(data));

    private static AiToolOutcome Refuse(string message) => new($"Refusé : {message}", IsError: true);

    private static AiTool Tool(string name, string description, string schema)
    {
        using var doc = JsonDocument.Parse(schema);
        return new AiTool(name, description, doc.RootElement.Clone());
    }

    /// <summary>Reads the tool inputs; a missing or wrong value is refused with a message for the tutor.</summary>
    private static class Inputs
    {
        public static Guid Guid(JsonElement input, string key) =>
            System.Guid.TryParse(OptionalText(input, key, 64), out var id) ? id : throw new PlanRuleException($"« {key} » doit être un identifiant valide.");

        public static string Text(JsonElement input, string key, int max) =>
            OptionalText(input, key, max) ?? throw new PlanRuleException($"« {key} » manque.");

        public static string? OptionalText(JsonElement input, string key, int max)
        {
            if (!input.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String)
                return null;
            var text = v.GetString()!.Trim();
            if (text.Length == 0)
                return null;
            return text.Length <= max ? text : throw new PlanRuleException($"« {key} » est trop long ({max} caractères au plus).");
        }
    }
}
