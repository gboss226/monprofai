using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Board;
using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Application.UseCases.Exercises;
using MonProfAI.Application.UseCases.Programme;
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
    private readonly CoursePlanTools? _planTools;
    private readonly CourseDocuments.CourseSupportTools? _supportTools;

    public CourseTutorSession(
        Conversation conversation,
        TutorPromptContext context,
        INotionRepository notions,
        IExerciseRepository exercises,
        IConversationRepository conversations,
        IReadOnlyList<Exercise>? courseExercises = null,
        string memory = "",
        CoursePlanTools? planTools = null,
        string plan = "",
        CourseDocuments.CourseSupportTools? supportTools = null)
    {
        _supportTools = supportTools;
        _conversation = conversation;
        _context = context;
        _notions = notions;
        _exercises = exercises;
        _conversations = conversations;
        _planTools = planTools;
        SystemPrompt = TutorPromptBuilder.Build(context) + "\n\n" + CourseTemplate.Value.Replace(
            "{{COURS}}", DescribeCourse(context) + memory + (plan.Length == 0 ? "" : "\n\n" + plan) + DescribeExercises(courseExercises ?? []));
    }

    public string SystemPrompt { get; }

    public IReadOnlyList<AiTool> Tools => BoardTools.Definitions.Concat(CourseTools)
        .Concat(_planTools is null ? [] : CoursePlanTools.Definitions)
        .Concat(_supportTools is null ? [] : CourseDocuments.CourseSupportTools.Definitions).ToList();

    public static readonly IReadOnlyList<AiTool> CourseTools = new[]
    {
        Tool("lire_progression",
            "Lit la maîtrise de l'élève sur la notion du cours et ses prérequis, et propose les notions qu'il devrait travailler (avec leur identifiant pour choisir_notion).",
            """{"type":"object","properties":{}}"""),
        Tool("chercher_notion",
            "Cherche dans le programme les notions qui correspondent à ce que l'élève veut travailler (ses mots : « les dérivées », « Pythagore », « les nombres complexes »). Renvoie les notions trouvées avec leur identifiant, leur classe et sa maîtrise.",
            """{"type":"object","properties":{"recherche":{"type":"string","description":"Les mots de l'élève sur ce qu'il veut travailler."}},"required":["recherche"]}"""),
        Tool("chercher_seances",
            "Cherche dans toutes ses séances précédentes celles qui parlent de quelque chose (une notion, un chapitre, une méthode, un exemple). Renvoie leur date, ton bilan, les exercices faits (réussis ou non) et les formules du tableau : appuie-toi dessus pour expliquer (« tu te souviens, le 12 novembre… »).",
            """{"type":"object","properties":{"recherche":{"type":"string","description":"Quelques mots : « fractions », « Pythagore », « équations ». "}},"required":["recherche"]}"""),
        Tool("choisir_notion",
            "Fixe la notion du cours (par son identifiant, tiré de lire_progression ou de chercher_notion). Obligatoire avant proposer_exercice.",
            """{"type":"object","properties":{"notion_id":{"type":"string"}},"required":["notion_id"]}"""),
        Tool("proposer_exercice",
            "Donne un exercice sur la notion du cours (ou sur une autre notion avec notion_id, pour un examen qui couvre plusieurs notions). Il s'affiche à l'élève et est enregistré ; garde son identifiant pour donner_indice et enregistrer_reponse.",
            """{"type":"object","properties":{"enonce":{"type":"string","description":"Énoncé complet et précis, formules en LaTeX entre $...$."},"notion_id":{"type":"string","description":"Facultatif : la notion de l'exercice si ce n'est pas celle du cours (identifiant tiré de lire_progression ou chercher_notion)."}},"required":["enonce"]}"""),
        Tool("donner_indice",
            "Donne un indice sur un exercice du cours : niveau 1 = rappel de la notion, 2 = méthode, 3 = première étape, 4 = solution complète. Les niveaux se débloquent dans l'ordre ; la solution n'est permise qu'après les trois premiers ou trois réponses fausses.",
            """{"type":"object","properties":{"exercice_id":{"type":"string"},"niveau":{"type":"integer","minimum":1,"maximum":4},"contenu":{"type":"string","description":"Le texte de l'indice, formules en LaTeX entre $...$."}},"required":["exercice_id","niveau","contenu"]}"""),
        Tool("enregistrer_reponse",
            "Enregistre une réponse de l'élève à un exercice du cours et ton analyse, avant de lui répondre : sa progression en dépend. Enregistre chaque erreur (même à une étape intermédiaire) et la réponse finale juste ; une étape intermédiaire juste n'est pas enregistrée (finale=false).",
            """{"type":"object","properties":{"exercice_id":{"type":"string"},"reponse":{"type":"string","description":"Sa réponse ou son étape, telle qu'il l'a donnée."},"analyse":{"type":"string","enum":["juste","erreur_calcul","erreur_methode"],"description":"juste ; erreur_calcul = la méthode est bonne mais un calcul est faux ; erreur_methode = mauvaise méthode ou notion mal comprise."},"finale":{"type":"boolean","description":"true si c'est la réponse à tout l'exercice (défaut), false pour une étape intermédiaire."},"notion_en_difficulte":{"type":"string","description":"Pour erreur_methode : l'identifiant de la notion qui pose problème (défaut : celle de l'exercice)."},"commentaire":{"type":"string","description":"Une phrase : où est l'erreur, ou ce qui est juste."}},"required":["exercice_id","reponse","analyse"]}"""),
        Tool("enregistrer_bilan",
            "Enregistre le bilan de la séance, quand tu le fais (fin de séance ou l'élève veut s'arrêter). La prochaine séance commencera à partir de lui.",
            """{"type":"object","properties":{"resume":{"type":"string","description":"Trois à cinq phrases : ce qu'on a vu, ce qu'il a réussi, où il bloquait."},"a_revoir":{"type":"string","description":"Le point précis à reprendre au début de la prochaine séance (par exemple « l'argument d'un nombre complexe »)."}},"required":["resume"]}"""),
        Tool("chrono",
            "Affiche un chrono à l'élève, ou l'arrête. Pour un exercice : mode indicatif (repère, sans pénalité) ou defi (temps limité). Pour un examen : mode examen avec une partie par exercice ou groupe d'exercices et son temps. Il démarre quand ta réponse est entièrement affichée : donne l'exercice ou tout le sujet dans la même réponse. Si l'élève a choisi une durée, le total fait exactement cette durée. L'élève peut le mettre en pause ou le désactiver ; à la fin, l'élève est prévenu de ta part et toi aussi.",
            """{"type":"object","properties":{"action":{"type":"string","enum":["demarrer","arreter"]},"mode":{"type":"string","enum":["indicatif","defi","examen"]},"libelle":{"type":"string","description":"Ce que l'on chronomètre (« Exercice 1 », « Examen : nombres complexes »)."},"minutes":{"type":"number","description":"Durée totale, si le chrono n'a pas de parties."},"parties":{"type":"array","description":"Pour un examen : les parties dans l'ordre, chacune avec son temps.","items":{"type":"object","properties":{"libelle":{"type":"string"},"minutes":{"type":"number"}},"required":["libelle","minutes"]}}},"required":["action"]}"""),
    };

    public const int MaxTimerMinutes = 240;
    public const int MaxTimerParts = 10;

    public async Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken cancellationToken)
    {
        if (BoardTools.IsBoardTool(name))
            return BoardTools.Execute(name, input);
        if (_planTools is not null && CoursePlanTools.IsPlanTool(name))
            return await _planTools.ExecuteAsync(name, input, cancellationToken);
        if (_supportTools is not null && CourseDocuments.CourseSupportTools.IsSupportTool(name))
            return await _supportTools.ExecuteAsync(name, input, cancellationToken);

        try
        {
            return name switch
            {
                "lire_progression" => await ReadProgressAsync(cancellationToken),
                "chercher_notion" => await SearchNotionAsync(input, cancellationToken),
                "chercher_seances" => await SearchSessionsAsync(input, cancellationToken),
                "choisir_notion" => await ChooseNotionAsync(input, cancellationToken),
                "proposer_exercice" => await GiveExerciseAsync(input, cancellationToken),
                "donner_indice" => await GiveHintAsync(input, cancellationToken),
                "enregistrer_reponse" => await RecordAnswerAsync(input, cancellationToken),
                "chrono" => Timer(input),
                "enregistrer_bilan" => await SaveSummaryAsync(input, cancellationToken),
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
        var notions = StudentScope.From(_context.Profile).Notions(await _notions.GetReferentialAsync(ct));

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
            sb.Append($"- {s.Notion.Id} : « {s.Notion.Title} » ({s.Notion.Chapter.Subject.Name}, {s.Notion.Chapter.Title}, {TutorPromptBuilder.LevelLabel(s.Notion.Chapter.SchoolLevel)}), maîtrise {Percent(masteries, s.Notion.Id)}. {s.Reason}\n");

        var difficulties = await _exercises.ListRecentDifficultiesAsync(_conversation.UserId, 20, ct);
        var byNotion = difficulties.Where(a => a.DifficultyNotion is not null)
            .GroupBy(a => a.DifficultyNotionId!.Value)
            .Select(g => (Notion: g.First().DifficultyNotion!, Count: g.Count(), Last: g.Max(a => a.CreatedAt)))
            .OrderByDescending(x => x.Last)
            .Take(5)
            .ToList();
        if (byNotion.Count > 0)
        {
            sb.Append("Erreurs de méthode récentes (notions en difficulté) :\n");
            foreach (var d in byNotion)
                sb.Append($"- {d.Notion.Id} : « {d.Notion.Title} », {d.Count} erreur(s), maîtrise {Percent(masteries, d.Notion.Id)}\n");
        }
        return new AiToolOutcome(sb.ToString().TrimEnd());
    }

    private async Task<AiToolOutcome> SearchNotionAsync(JsonElement input, CancellationToken ct)
    {
        var query = Text(input, "recherche", 300);
        var level = _context.Profile is { OnboardingCompleted: true } p ? p.SchoolLevel : (SchoolLevel?)null;
        var masteries = (await _notions.GetAllMasteriesAsync(_conversation.UserId, ct))
            .ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var notions = StudentScope.From(_context.Profile).Notions(await _notions.GetReferentialAsync(ct));

        var found = NotionSearch.Find(query, notions, level);
        if (found.Count == 0)
            return new AiToolOutcome(
                "Aucune notion du programme de ses matières ne correspond. Si c'est une autre matière ou un point hors programme, aide-le quand même à partir de son cours (sans choisir de notion). Sinon, demande à l'élève de préciser (le chapitre, un exemple d'exercice), ou propose-lui les suggestions de lire_progression.");

        var sb = new StringBuilder("Notions trouvées (la plus proche d'abord) :\n");
        foreach (var n in found)
            sb.Append($"- {n.Id} : « {n.Title} » ({n.Chapter.Subject.Name}, {n.Chapter.Title}, {TutorPromptBuilder.LevelLabel(n.Chapter.SchoolLevel)}), maîtrise {Percent(masteries, n.Id)}\n");
        sb.Append("Choisis celle qui correspond à sa demande avec choisir_notion ; si plusieurs conviennent vraiment, demande-lui laquelle.");
        return new AiToolOutcome(sb.ToString());
    }

    /// <summary>Past sessions searched by the tool.</summary>
    public const int SessionsSearched = 60;

    private async Task<AiToolOutcome> SearchSessionsAsync(JsonElement input, CancellationToken ct)
    {
        var query = Text(input, "recherche", 200);
        var past = await _conversations.ListRecentCoursesAsync(_conversation.UserId, _conversation.Id, SessionsSearched, ct);
        var texts = new List<SessionText>();
        var exercisesById = new Dictionary<Guid, IReadOnlyList<Exercise>>();
        foreach (var c in past)
        {
            var exercises = await _exercises.ListForConversationAsync(c.Id, _conversation.UserId, ct);
            exercisesById[c.Id] = exercises;
            texts.Add(new SessionText(c.Id, c.UpdatedAt, c.Title ?? c.Notion?.Title ?? "Cours particulier", c.Notion?.Title, null, c.Summary,
                exercises.Select(e => e.Statement).ToList()));
        }

        var found = SessionSearch.Find(query, texts);
        if (found.Count == 0)
            return new AiToolOutcome(past.Count == 0
                ? "C'est sa première séance avec toi : pas d'historique."
                : $"Aucune de ses {past.Count} séances précédentes ne parle de « {query} ». Explique à partir de ce qu'il sait déjà (lire_progression).");

        var sb = new StringBuilder($"Séances précédentes sur « {query} » (la plus proche d'abord) :\n");
        foreach (var f in found)
        {
            var course = past.First(c => c.Id == f.Id);
            sb.Append($"\n- Le {f.Date.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} : « {f.Name} »");
            if (f.Notion is not null && f.Notion != f.Name)
                sb.Append($" (notion « {f.Notion} »)");
            sb.Append('\n');
            if (!string.IsNullOrWhiteSpace(f.Summary))
                sb.Append($"  Ton bilan : {f.Summary.ReplaceLineEndings(" ")}\n");
            foreach (var e in exercisesById[f.Id].Take(4))
            {
                var state = e.Result is null ? "pas fini" : e.Result.Succeeded ? "réussi" : "raté";
                var statement = e.Statement.ReplaceLineEndings(" ");
                sb.Append($"  Exercice ({state}) : {(statement.Length > 160 ? statement[..160] + "…" : statement)}\n");
            }
            var messages = await _conversations.GetLastMessagesAsync(course.Id, 200, ct);
            var formulas = Home.HomeRules.LastFormulas(messages.Select(m => m.Board), 4);
            if (formulas.Count > 0)
                sb.Append($"  Au tableau : {string.Join(" ; ", formulas.Select(x => $"${x}$"))}\n");
        }
        sb.Append("\nRappelle-lui en une phrase ce qu'il avait vu ou réussi ce jour-là (l'exemple, la formule, l'erreur), puis relie-le à ce qu'on fait maintenant.");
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
        var statement = Text(input, "enonce", ExerciseLimits.MaxStatementLength);
        Guid notionId;
        if (OptionalText(input, "notion_id", 64) is not null)
        {
            var notion = await _notions.GetByIdAsync(Guid(input, "notion_id"), ct)
                ?? throw new CourseToolException("cette notion n'existe pas ; prends un identifiant de lire_progression ou chercher_notion.");
            notionId = notion.Id;
        }
        else
        {
            notionId = _conversation.NotionId
                ?? throw new CourseToolException("choisis d'abord la notion du cours avec choisir_notion.");
        }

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
        var (correct, kind) = ReadAnalysis(input);
        var comment = OptionalText(input, "commentaire", 1000) ?? "";
        var final = !input.TryGetProperty("finale", out var f) || f.ValueKind != JsonValueKind.False;

        // A right intermediate step is not an answer to the exercise: nothing to save, the exercise goes on.
        if (correct && !final)
            return new AiToolOutcome("Étape juste : rien n'est enregistré, l'exercice continue. Enregistre sa réponse finale quand il l'aura.");

        Notion? difficulty = null;
        if (kind == AttemptErrorKind.Method)
        {
            difficulty = OptionalText(input, "notion_en_difficulte", 64) is null
                ? exercise.Notion
                : await _notions.GetByIdAsync(Guid(input, "notion_en_difficulte"), ct)
                  ?? throw new CourseToolException("« notion_en_difficulte » : cette notion n'existe pas.");
        }

        var attempt = new ExerciseAttempt
        {
            ExerciseId = exercise.Id, Answer = answer, IsCorrect = correct, Feedback = comment, CreatedAt = DateTime.UtcNow,
            ErrorKind = kind, DifficultyNotionId = difficulty?.Id,
        };
        var status = correct || exercise.Status == ExerciseStatus.Solved ? ExerciseStatus.Solved : ExerciseStatus.InProgress;
        await _exercises.AddAttemptAsync(attempt, status, ct);

        var result = correct
            ? await ExerciseCompletion.FinishAsync(_exercises, exercise, succeeded: true,
                hintsUsed: exercise.Hints.Count, attempts: exercise.Attempts.Count + 1, ct)
            : null;

        var payload = Event("reponse", ("exercice_id", exercise.Id.ToString()), ("reponse", answer), ("juste", correct),
            ("erreur", ErrorKindName(kind)), ("notion_en_difficulte", difficulty?.Title));
        AddResult(payload, result);
        var told = result is null
            ? correct ? "Réponse enregistrée (l'exercice était déjà terminé)."
            : kind == AttemptErrorKind.Calculation ? "Erreur de calcul enregistrée. Montre-lui où chercher, sans corriger."
            : $"Erreur de méthode enregistrée{(difficulty is null ? "" : $" (notion en difficulté : « {difficulty.Title} »)")}."
            : $"Réponse juste enregistrée : exercice réussi. Maîtrise de la notion : {result.MasteryBefore:P0} → {result.MasteryAfter:P0}.";
        return new AiToolOutcome(told, Payload: payload);
    }

    private async Task<AiToolOutcome> SaveSummaryAsync(JsonElement input, CancellationToken ct)
    {
        var summary = Text(input, "resume", 1500);
        var review = OptionalText(input, "a_revoir", 300);
        var text = review is null ? summary : $"{summary} À revoir : {review}";
        await _conversations.SetSummaryAsync(_conversation.Id, _conversation.UserId, text.Length <= 2000 ? text : text[..2000], ct);
        return new AiToolOutcome("Bilan enregistré : la prochaine séance commencera par là.");
    }

    /// <summary>The verdict: <c>analyse</c>, or the older <c>juste</c> boolean when it is missing.</summary>
    private static (bool Correct, AttemptErrorKind Kind) ReadAnalysis(JsonElement input)
    {
        switch (OptionalText(input, "analyse", 32))
        {
            case "juste": return (true, AttemptErrorKind.None);
            case "erreur_calcul": return (false, AttemptErrorKind.Calculation);
            case "erreur_methode": return (false, AttemptErrorKind.Method);
            case null:
                if (input.TryGetProperty("juste", out var j) && j.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    return (j.GetBoolean(), AttemptErrorKind.None);
                throw new CourseToolException("« analyse » manque : juste, erreur_calcul ou erreur_methode.");
            default:
                throw new CourseToolException("« analyse » doit valoir juste, erreur_calcul ou erreur_methode.");
        }
    }

    private static string? ErrorKindName(AttemptErrorKind kind) => kind switch
    {
        AttemptErrorKind.Calculation => "calcul",
        AttemptErrorKind.Method => "methode",
        _ => null,
    };

    /// <summary>Starts or stops the timer on the student's page. Only checked here: the page counts the time.</summary>
    private static AiToolOutcome Timer(JsonElement input)
    {
        var action = OptionalText(input, "action", 16);
        if (action == "arreter")
            return new AiToolOutcome("Chrono arrêté.", Payload: Event("chrono", ("action", "arreter")));
        if (action != "demarrer")
            throw new CourseToolException("« action » doit valoir demarrer ou arreter.");

        var mode = OptionalText(input, "mode", 16) ?? "indicatif";
        if (mode is not ("indicatif" or "defi" or "examen"))
            throw new CourseToolException("« mode » doit valoir indicatif, defi ou examen.");
        var label = OptionalText(input, "libelle", 120) ?? (mode == "examen" ? "Examen" : "Exercice");

        var parts = new JsonArray();
        if (input.TryGetProperty("parties", out var p) && p.ValueKind == JsonValueKind.Array && p.GetArrayLength() > 0)
        {
            if (p.GetArrayLength() > MaxTimerParts)
                throw new CourseToolException($"{MaxTimerParts} parties au plus.");
            var index = 0;
            foreach (var part in p.EnumerateArray())
            {
                index++;
                parts.Add(new JsonObject
                {
                    ["libelle"] = OptionalText(part, "libelle", 120) ?? $"Partie {index}",
                    ["minutes"] = Minutes(part, $"partie {index}"),
                });
            }
        }
        else
        {
            parts.Add(new JsonObject { ["libelle"] = label, ["minutes"] = Minutes(input, "minutes") });
        }

        var total = parts.Sum(x => x!["minutes"]!.GetValue<double>());
        if (total > MaxTimerMinutes)
            throw new CourseToolException($"le chrono ne peut pas dépasser {MaxTimerMinutes} minutes en tout.");

        var payload = Event("chrono", ("action", "demarrer"), ("mode", mode), ("libelle", label), ("minutes", total));
        payload.Data["parties"] = parts;
        var note = mode switch
        {
            "defi" => "Mode défi : le temps est limité.",
            "examen" => "Examen : pas de correction ni d'indice avant la fin.",
            _ => "Chrono indicatif : c'est un repère, sans pénalité.",
        };
        return new AiToolOutcome(
            $"Chrono affiché : {label}, {total.ToString("0.#", CultureInfo.InvariantCulture)} min en {parts.Count} partie(s). {note} L'élève peut le mettre en pause ou le désactiver ; un message te préviendra quand le temps sera écoulé.",
            Payload: payload);
    }

    private static double Minutes(JsonElement input, string what)
    {
        if (!input.TryGetProperty("minutes", out var m) || !m.TryGetDouble(out var minutes))
            throw new CourseToolException($"« minutes » manque ({what}).");
        if (minutes < 1 || minutes > MaxTimerMinutes)
            throw new CourseToolException($"chaque durée doit être entre 1 et {MaxTimerMinutes} minutes ({what}).");
        return Math.Round(minutes, 1);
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
        ? $"La notion du cours est « {notion.Title} ». Appelle lire_progression si tu veux le détail de ses prérequis."
        : """
          **Aucune notion n'est encore choisie : c'est l'élève qui décide de ce qu'on travaille.**
          - Pour ouvrir la séance, appelle lire_progression, puis salue l'élève par son prénom et demande-lui ce qu'il veut faire aujourd'hui, en deux ou trois phrases au plus. Tu peux citer en une phrase deux ou trois idées tirées des suggestions (« par exemple… »). N'explique rien, ne dessine rien et ne crée aucun plan tant qu'il n'a pas répondu.
          - Quand il dit ce qu'il veut faire, trouve la notion avec chercher_notion et crée le plan avec creer_plan (il fixe aussi la notion du cours). S'il te laisse choisir (« je ne sais pas », « ce que tu veux »), propose la première suggestion de lire_progression et attends son accord.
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
            var calculation = exercise.Attempts.Count(a => a.ErrorKind == AttemptErrorKind.Calculation);
            var method = exercise.Attempts.Count(a => a.ErrorKind == AttemptErrorKind.Method);
            var errors = calculation + method == 0 ? "" : $" ({calculation} erreur(s) de calcul, {method} de méthode)";
            text.Append(CultureInfo.InvariantCulture,
                $"- Exercice {number} (exercice_id : {exercise.Id}) — {state} ; {exercise.Attempts.Count} réponse(s) enregistrée(s) dont {correct} juste(s){errors} ; indices donnés : {(exercise.Hints.Count == 0 ? "aucun" : string.Join(", ", exercise.Hints.Select(h => h.Level).Order()))}.\n");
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
