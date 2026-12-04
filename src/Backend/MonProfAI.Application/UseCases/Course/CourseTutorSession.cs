using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Board;
using MonProfAI.Application.UseCases.Exercises;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>A course event for the page (exercise given, hint, answer, result). Never sent to the model.</summary>
public sealed record CourseEventPayload(JsonObject Data);

/// <summary>
/// The guided course: the tutor's prompt plus <c>CoursePrompt.md</c>, the board tools and the course tools.
/// Every course tool is checked on the server: the exercise must belong to this course, hints follow
/// <see cref="HintRules"/>, and mastery only moves through <see cref="ExerciseCompletion"/> (the model never sets a score).
/// </summary>
public sealed class CourseTutorSession : ITutorSession
{
    public const int MaxSuggestions = 5;

    private static readonly Lazy<string> CourseTemplate = new(LoadTemplate);

    private readonly Conversation _conversation;
    private readonly TutorPromptContext _context;
    private readonly INotionRepository _notions;
    private readonly IExerciseRepository _exercises;
    private readonly IConversationRepository _conversations;

    public CourseTutorSession(
        Conversation conversation,
        TutorPromptContext context,
        INotionRepository notions,
        IExerciseRepository exercises,
        IConversationRepository conversations,
        IReadOnlyList<Exercise>? courseExercises = null)
    {
        _conversation = conversation;
        _context = context;
        _notions = notions;
        _exercises = exercises;
        _conversations = conversations;
        SystemPrompt = TutorPromptBuilder.Build(context) + "\n\n" + CourseTemplate.Value.Replace(
            "{{COURS}}", DescribeCourse(context) + DescribeExercises(courseExercises ?? []));
    }

    public string SystemPrompt { get; }

    public IReadOnlyList<AiTool> Tools => BoardTools.Definitions.Concat(CourseTools).ToList();

    public static readonly IReadOnlyList<AiTool> CourseTools = new[]
    {
        Tool("lire_progression",
            "Lit la maîtrise de l'élève sur la notion du cours et ses prérequis, et propose les notions qu'il devrait travailler (avec leur identifiant pour choisir_notion).",
            """{"type":"object","properties":{}}"""),
        Tool("chercher_notion",
            "Cherche dans le programme les notions qui correspondent à ce que l'élève veut travailler (ses mots : « les dérivées », « Pythagore », « les nombres complexes »). Renvoie les notions trouvées avec leur identifiant, leur classe et sa maîtrise.",
            """{"type":"object","properties":{"recherche":{"type":"string","description":"Les mots de l'élève sur ce qu'il veut travailler."}},"required":["recherche"]}"""),
        Tool("choisir_notion",
            "Fixe la notion du cours (par son identifiant, tiré de lire_progression ou de chercher_notion). Obligatoire avant proposer_exercice.",
            """{"type":"object","properties":{"notion_id":{"type":"string"}},"required":["notion_id"]}"""),
        Tool("proposer_exercice",
            "Donne un exercice court sur la notion du cours. Il s'affiche à l'élève et est enregistré ; garde son identifiant pour donner_indice et enregistrer_reponse.",
            """{"type":"object","properties":{"enonce":{"type":"string","description":"Énoncé complet et précis, formules en LaTeX entre $...$."}},"required":["enonce"]}"""),
        Tool("donner_indice",
            "Donne un indice sur un exercice du cours : niveau 1 = rappel de la notion, 2 = méthode, 3 = première étape, 4 = solution complète. Les niveaux se débloquent dans l'ordre ; la solution n'est permise qu'après les trois premiers ou trois réponses fausses.",
            """{"type":"object","properties":{"exercice_id":{"type":"string"},"niveau":{"type":"integer","minimum":1,"maximum":4},"contenu":{"type":"string","description":"Le texte de l'indice, formules en LaTeX entre $...$."}},"required":["exercice_id","niveau","contenu"]}"""),
        Tool("enregistrer_reponse",
            "Enregistre une réponse de l'élève à un exercice du cours et ton verdict. À appeler pour chaque réponse, avant de lui répondre : sa progression en dépend.",
            """{"type":"object","properties":{"exercice_id":{"type":"string"},"reponse":{"type":"string","description":"Sa réponse, telle qu'il l'a donnée."},"juste":{"type":"boolean"},"commentaire":{"type":"string","description":"Une phrase : ce qui est juste ou où est l'erreur."}},"required":["exercice_id","reponse","juste"]}"""),
    };

    public async Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken cancellationToken)
    {
        if (BoardTools.IsBoardTool(name))
            return BoardTools.Execute(name, input);

        try
        {
            return name switch
            {
                "lire_progression" => await ReadProgressAsync(cancellationToken),
                "chercher_notion" => await SearchNotionAsync(input, cancellationToken),
                "choisir_notion" => await ChooseNotionAsync(input, cancellationToken),
                "proposer_exercice" => await GiveExerciseAsync(input, cancellationToken),
                "donner_indice" => await GiveHintAsync(input, cancellationToken),
                "enregistrer_reponse" => await RecordAnswerAsync(input, cancellationToken),
                _ => Refuse($"L'outil {name} n'existe pas."),
            };
        }
        catch (CourseToolException ex)
        {
            return Refuse(ex.Message);
        }
    }

    private async Task<AiToolOutcome> ReadProgressAsync(CancellationToken ct)
    {
        var level = _context.Profile is { OnboardingCompleted: true } p ? p.SchoolLevel : (SchoolLevel?)null;
        var masteries = (await _notions.GetAllMasteriesAsync(_conversation.UserId, ct))
            .ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var notions = (await _notions.GetReferentialAsync(ct))
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => { n.Chapter = c; c.Subject = s; return n; })))
            .ToList();

        var sb = new StringBuilder();
        sb.Append(level is { } l ? $"Classe de l'élève : {TutorPromptBuilder.LevelLabel(l)}.\n" : "Classe de l'élève inconnue (profil non rempli).\n");
        if (_conversation.NotionId is { } current && notions.FirstOrDefault(n => n.Id == current) is { } notion)
        {
            sb.Append($"Notion du cours : « {notion.Title} » ({notion.Id}), maîtrise {Percent(masteries, notion.Id)}.\n");
            foreach (var pre in notion.Prerequisites)
            {
                var title = notions.FirstOrDefault(n => n.Id == pre.PrerequisiteNotionId)?.Title ?? "?";
                sb.Append($"- prérequis « {title} » : {Percent(masteries, pre.PrerequisiteNotionId)}\n");
            }
        }

        var suggestions = CourseRecommender.Suggest(level, notions, masteries, MaxSuggestions);
        sb.Append(suggestions.Count == 0 ? "Aucune suggestion : toutes les notions de sa classe sont maîtrisées.\n" : "Notions suggérées, dans l'ordre :\n");
        foreach (var s in suggestions)
            sb.Append($"- {s.Notion.Id} : « {s.Notion.Title} » ({s.Notion.Chapter.Title}, {TutorPromptBuilder.LevelLabel(s.Notion.Chapter.SchoolLevel)}), maîtrise {Percent(masteries, s.Notion.Id)}. {s.Reason}\n");
        return new AiToolOutcome(sb.ToString().TrimEnd());
    }

    private async Task<AiToolOutcome> SearchNotionAsync(JsonElement input, CancellationToken ct)
    {
        var query = Text(input, "recherche", 300);
        var level = _context.Profile is { OnboardingCompleted: true } p ? p.SchoolLevel : (SchoolLevel?)null;
        var masteries = (await _notions.GetAllMasteriesAsync(_conversation.UserId, ct))
            .ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var notions = (await _notions.GetReferentialAsync(ct))
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => { n.Chapter = c; c.Subject = s; return n; })))
            .ToList();

        var found = NotionSearch.Find(query, notions, level);
        if (found.Count == 0)
            return new AiToolOutcome(
                "Aucune notion du programme ne correspond. Demande à l'élève de préciser (le chapitre, un exemple d'exercice), ou propose-lui les suggestions de lire_progression.");

        var sb = new StringBuilder("Notions trouvées (la plus proche d'abord) :\n");
        foreach (var n in found)
            sb.Append($"- {n.Id} : « {n.Title} » ({n.Chapter.Title}, {TutorPromptBuilder.LevelLabel(n.Chapter.SchoolLevel)}), maîtrise {Percent(masteries, n.Id)}\n");
        sb.Append("Choisis celle qui correspond à sa demande avec choisir_notion ; si plusieurs conviennent vraiment, demande-lui laquelle.");
        return new AiToolOutcome(sb.ToString());
    }

    private async Task<AiToolOutcome> ChooseNotionAsync(JsonElement input, CancellationToken ct)
    {
        var id = Guid(input, "notion_id");
        var notion = await _notions.GetByIdAsync(id, ct) ?? throw new CourseToolException("cette notion n'existe pas.");
        await _conversations.SetNotionAsync(_conversation.Id, _conversation.UserId, notion.Id, ct);
        _conversation.NotionId = notion.Id;
        return new AiToolOutcome(
            $"Notion du cours : « {notion.Title} » ({notion.Chapter.Title}, {TutorPromptBuilder.LevelLabel(notion.Chapter.SchoolLevel)})." +
            (string.IsNullOrWhiteSpace(notion.ShortDescription) ? "" : $" {notion.ShortDescription}"),
            Payload: Event("notion", ("notion_id", notion.Id.ToString()), ("titre", notion.Title), ("chapitre", notion.Chapter.Title)));
    }

    private async Task<AiToolOutcome> GiveExerciseAsync(JsonElement input, CancellationToken ct)
    {
        if (_conversation.NotionId is not { } notionId)
            throw new CourseToolException("choisis d'abord la notion du cours avec choisir_notion.");
        var statement = Text(input, "enonce", ExerciseLimits.MaxStatementLength);

        var exercise = await _exercises.CreateAsync(new Exercise
        {
            UserId = _conversation.UserId,
            NotionId = notionId,
            ConversationId = _conversation.Id,
            Statement = statement,
            NotionDetected = false,
            Status = ExerciseStatus.ToSolve,
            CreatedAt = DateTime.UtcNow,
        }, ct);

        return new AiToolOutcome($"Exercice enregistré, identifiant {exercise.Id}. Il est affiché à l'élève.",
            Payload: Event("exercice", ("exercice_id", exercise.Id.ToString()), ("enonce", statement)));
    }

    private async Task<AiToolOutcome> GiveHintAsync(JsonElement input, CancellationToken ct)
    {
        var exercise = await OwnExerciseAsync(input, ct);
        var level = input.TryGetProperty("niveau", out var n) && n.TryGetInt32(out var lv) ? lv : 0;
        var content = Text(input, "contenu", 4000);

        if (exercise.Hints.Any(h => h.Level == level))
            throw new CourseToolException($"l'indice {level} a déjà été donné pour cet exercice ; passe au suivant ou aide-le autrement.");
        var decision = HintRules.CanUnlock(exercise, level);
        if (!decision.Allowed)
            throw new CourseToolException(decision.Reason!);

        var hint = new ExerciseHint { ExerciseId = exercise.Id, Level = level, Content = content, CreatedAt = DateTime.UtcNow };
        var status = exercise.Status == ExerciseStatus.Solved ? ExerciseStatus.Solved : ExerciseStatus.InProgress;
        if (!await _exercises.AddHintAsync(hint, status, ct))
            throw new CourseToolException($"l'indice {level} vient déjà d'être donné.");

        var result = level == HintLevels.Solution && exercise.Status != ExerciseStatus.Solved
            ? await ExerciseCompletion.FinishAsync(_exercises, exercise, succeeded: false,
                hintsUsed: exercise.Hints.Count + 1, attempts: exercise.Attempts.Count, ct)
            : null;

        var payload = Event("indice", ("exercice_id", exercise.Id.ToString()), ("niveau", level),
            ("titre", ExercisePrompts.LevelTitles[level]), ("contenu", content));
        AddResult(payload, result);
        return new AiToolOutcome(
            result is null
                ? $"Indice {level} affiché à l'élève."
                : "Solution affichée. L'exercice compte comme non réussi pour sa progression.",
            Payload: payload);
    }

    private async Task<AiToolOutcome> RecordAnswerAsync(JsonElement input, CancellationToken ct)
    {
        var exercise = await OwnExerciseAsync(input, ct);
        var answer = Text(input, "reponse", HintLevels.MaxAnswerLength);
        if (!input.TryGetProperty("juste", out var j) || j.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new CourseToolException("« juste » doit valoir true ou false.");
        var correct = j.GetBoolean();
        var comment = OptionalText(input, "commentaire", 1000) ?? "";

        var attempt = new ExerciseAttempt
        {
            ExerciseId = exercise.Id, Answer = answer, IsCorrect = correct, Feedback = comment, CreatedAt = DateTime.UtcNow,
        };
        var status = correct || exercise.Status == ExerciseStatus.Solved ? ExerciseStatus.Solved : ExerciseStatus.InProgress;
        await _exercises.AddAttemptAsync(attempt, status, ct);

        var result = correct
            ? await ExerciseCompletion.FinishAsync(_exercises, exercise, succeeded: true,
                hintsUsed: exercise.Hints.Count, attempts: exercise.Attempts.Count + 1, ct)
            : null;

        var payload = Event("reponse", ("exercice_id", exercise.Id.ToString()), ("reponse", answer), ("juste", correct));
        AddResult(payload, result);
        var told = result is null
            ? correct ? "Réponse enregistrée (l'exercice était déjà terminé)." : "Réponse fausse enregistrée."
            : $"Réponse juste enregistrée : exercice réussi. Maîtrise de la notion : {result.MasteryBefore:P0} → {result.MasteryAfter:P0}.";
        return new AiToolOutcome(told, Payload: payload);
    }

    private async Task<Exercise> OwnExerciseAsync(JsonElement input, CancellationToken ct)
    {
        var id = Guid(input, "exercice_id");
        var exercise = await _exercises.GetOwnedAsync(id, _conversation.UserId, ct);
        // Only the exercises of this course: an id from elsewhere is refused like an unknown one.
        if (exercise is null || exercise.ConversationId != _conversation.Id)
            throw new CourseToolException("cet exercice n'existe pas dans ce cours ; utilise l'identifiant donné par proposer_exercice.");
        return exercise;
    }

    private static void AddResult(CourseEventPayload payload, ExerciseResult? result)
    {
        if (result is null)
            return;
        payload.Data["resultat"] = new JsonObject
        {
            ["reussi"] = result.Succeeded,
            ["indices"] = result.HintsUsed,
            ["essais"] = result.Attempts,
            ["maitrise_avant"] = result.MasteryBefore,
            ["maitrise_apres"] = result.MasteryAfter,
        };
    }

    private static string DescribeCourse(TutorPromptContext context) => context.Notion is { } notion
        ? $"La notion du cours est « {notion.Title} » : elle est fixée, inutile d'appeler choisir_notion sauf si l'élève demande à changer. Appelle lire_progression au début si tu veux le détail de ses prérequis."
        : """
          **Aucune notion n'est encore choisie : c'est l'élève qui décide de ce qu'on travaille.**
          - Pour ouvrir la séance, appelle lire_progression, puis salue l'élève par son prénom et demande-lui ce qu'il veut travailler aujourd'hui, en deux ou trois phrases au plus. Tu peux citer en une phrase deux ou trois idées tirées des suggestions (« par exemple… »). N'explique rien, ne dessine rien et ne choisis aucune notion tant qu'il n'a pas répondu.
          - Quand il dit ce qu'il veut travailler (un chapitre, une notion, un contrôle à préparer, un exercice qui le bloque), trouve la notion avec chercher_notion, puis appelle choisir_notion et annonce-la. S'il te laisse choisir (« je ne sais pas », « ce que tu veux »), prends la première suggestion de lire_progression.
          - S'il décrit un exercice précis, choisis la notion de cet exercice et travaille-le avec lui.
          """;

    /// <summary>The exercises already given in this course, with what is needed to go on with them.</summary>
    public static string DescribeExercises(IReadOnlyList<Exercise> exercises)
    {
        if (exercises.Count == 0)
            return "";

        var text = new StringBuilder("\n\n**Exercices déjà donnés dans ce cours** (du plus ancien au plus récent) :\n");
        var number = 0;
        foreach (var exercise in exercises)
        {
            number++;
            var state = exercise.Status == ExerciseStatus.Solved
                ? exercise.Result is { Succeeded: true } ? "réussi, terminé" : "terminé"
                : "en cours : l'élève n'a pas encore trouvé";
            var correct = exercise.Attempts.Count(a => a.IsCorrect);
            text.Append(CultureInfo.InvariantCulture,
                $"- Exercice {number} (exercice_id : {exercise.Id}) — {state} ; {exercise.Attempts.Count} réponse(s) enregistrée(s) dont {correct} juste(s) ; indices donnés : {(exercise.Hints.Count == 0 ? "aucun" : string.Join(", ", exercise.Hints.Select(h => h.Level).Order()))}.\n");
            text.Append("  Énoncé : ").Append(exercise.Statement.ReplaceLineEndings(" ")).Append('\n');
        }

        text.Append("Quand l'élève répond à un exercice en cours, appelle enregistrer_reponse avec son exercice_id ci-dessus avant de lui répondre.");
        return text.ToString();
    }

    private static string Percent(IReadOnlyDictionary<Guid, double> masteries, Guid notionId) =>
        masteries.TryGetValue(notionId, out var s) ? $"{s.ToString("P0", CultureInfo.GetCultureInfo("fr-FR"))}" : "jamais travaillée";

    private static CourseEventPayload Event(string type, params (string Key, object? Value)[] fields)
    {
        var data = new JsonObject { ["type"] = type };
        foreach (var (key, value) in fields)
            data[key] = JsonValue.Create(value);
        return new CourseEventPayload(data);
    }

    private static AiToolOutcome Refuse(string message) =>
        new($"Refusé : {message}", IsError: true);

    private static Guid Guid(JsonElement input, string key) =>
        System.Guid.TryParse(OptionalText(input, key, 64), out var id) ? id : throw new CourseToolException($"« {key} » doit être un identifiant valide.");

    private static string Text(JsonElement input, string key, int max) =>
        OptionalText(input, key, max) ?? throw new CourseToolException($"« {key} » manque.");

    private static string? OptionalText(JsonElement input, string key, int max)
    {
        if (!input.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String)
            return null;
        var text = v.GetString()!.Trim();
        if (text.Length == 0)
            return null;
        return text.Length <= max ? text : throw new CourseToolException($"« {key} » est trop long.");
    }

    private static AiTool Tool(string name, string description, string schema)
    {
        using var doc = JsonDocument.Parse(schema);
        return new AiTool(name, description, doc.RootElement.Clone());
    }

    public static string LoadTemplate()
    {
        var assembly = typeof(CourseTutorSession).Assembly;
        var resourceName = assembly.GetManifestResourceNames().Single(n => n.EndsWith("CoursePrompt.md"));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var template = Regex.Replace(reader.ReadToEnd(), @"<!--[\s\S]*?-->", string.Empty).Trim();
        var count = Regex.Matches(template, Regex.Escape("{{COURS}}")).Count;
        return count == 1 ? template : throw new InvalidOperationException($"CoursePrompt.md must contain {{{{COURS}}}} exactly once (found {count}).");
    }

    private sealed class CourseToolException : Exception
    {
        public CourseToolException(string message) : base(message) { }
    }
}
