using System.Text.Json;
using System.Text.Json.Nodes;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CourseDocuments;

/// <summary>
/// The tutor's tools on the teacher's course material: use what the student filed under a chapter, or ask him for it
/// (once per course). Both are sent to the page: the material used is shown, and the request shows an upload button.
/// </summary>
public sealed class CourseSupportTools
{
    private readonly Conversation _conversation;
    private readonly ICourseDocumentRepository _documents;
    private readonly IConversationRepository _conversations;

    public CourseSupportTools(Conversation conversation, ICourseDocumentRepository documents, IConversationRepository conversations)
    {
        _conversation = conversation;
        _documents = documents;
        _conversations = conversations;
    }

    public static readonly IReadOnlyList<AiTool> Definitions = new[]
    {
        Tool("utiliser_supports",
            "Prend pour cette séance le cours du professeur que l'élève a rangé dans un chapitre (liste de ton prompt). Renvoie le texte du support : construis le cours dessus. Les séances suivantes sur ce chapitre l'auront aussi.",
            """{"type":"object","properties":{"chapitre_id":{"type":"string","description":"Le chapitre_id de la liste."}},"required":["chapitre_id"]}"""),
        Tool("demander_support",
            "Demande à l'élève le cours de son professeur sur le sujet de la séance : un bouton pour l'envoyer s'affiche sous ton message. Une seule fois par séance, avant de créer le plan, quand aucun support ne correspond.",
            """{"type":"object","properties":{"sujet":{"type":"string","description":"Le sujet en quelques mots (« les fractions »), affiché sur le bouton."}},"required":["sujet"]}"""),
    };

    public static bool IsSupportTool(string name) => Definitions.Any(t => t.Name == name);

    public Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken ct) => name switch
    {
        "utiliser_supports" => UseAsync(input, ct),
        "demander_support" => AskAsync(input, ct),
        _ => Task.FromResult(Refuse($"L'outil {name} n'existe pas.")),
    };

    private async Task<AiToolOutcome> UseAsync(JsonElement input, CancellationToken ct)
    {
        if (!Guid.TryParse(Text(input, "chapitre_id"), out var id))
            return Refuse("« chapitre_id » doit être un identifiant de la liste.");
        var filed = await _documents.ListFiledAsync(_conversation.UserId, ct);
        var own = filed.Where(d => d.StudentChapterId == id).ToList();
        var programme = filed.Where(d => d.ChapterId == id).ToList();
        var documents = own.Count > 0 ? own : programme;
        if (documents.Count == 0)
            return Refuse("aucun support n'est rangé dans ce chapitre ; prends un chapitre_id de la liste, ou demande le support avec demander_support.");

        await _conversations.UpdateAsync(_conversation.Id, _conversation.UserId, c =>
        {
            if (own.Count > 0)
                c.StudentChapterId = id;
            else
                c.SupportChapterId = id;
        }, ct);
        if (own.Count > 0)
            _conversation.StudentChapterId = id;
        else
            _conversation.SupportChapterId = id;

        return new AiToolOutcome(
            "Support pris pour la séance. Dis à l'élève en une phrase que tu suis le cours de son professeur, puis crée le plan." +
            CourseDocumentRules.Describe(documents),
            Payload: new CourseEventPayload(Event(documents)));
    }

    private async Task<AiToolOutcome> AskAsync(JsonElement input, CancellationToken ct)
    {
        var topic = Text(input, "sujet");
        if (_conversation.SupportAsked)
            return Refuse("tu as déjà demandé son support dans cette séance : s'il n'en a pas, construis le cours toi-même.");
        await _conversations.UpdateAsync(_conversation.Id, _conversation.UserId, c => c.SupportAsked = true, ct);
        _conversation.SupportAsked = true;
        return new AiToolOutcome(
            "Le bouton pour envoyer son support est affiché sous ton message. Demande-le-lui en une phrase et attends sa réponse avant de créer le plan.",
            Payload: new CourseEventPayload(new JsonObject { ["type"] = "demande_support", ["sujet"] = topic }));
    }

    /// <summary>The « supports » event: the documents the course now follows, as the page lists them.</summary>
    public static JsonObject Event(IEnumerable<CourseDocument> documents) => new()
    {
        ["type"] = "supports",
        ["documents"] = new JsonArray(documents.Select(d => (JsonNode)JsonSerializer.SerializeToNode(
            CourseDocumentDto.From(d), new JsonSerializerOptions(JsonSerializerDefaults.Web))!).ToArray()),
    };

    private static string? Text(JsonElement input, string key) =>
        input.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString()!.Trim() is { Length: > 0 and <= 120 } t ? t : null;

    private static AiToolOutcome Refuse(string message) => new($"Refusé : {message}", IsError: true);

    private static AiTool Tool(string name, string description, string schema)
    {
        using var doc = JsonDocument.Parse(schema);
        return new AiTool(name, description, doc.RootElement.Clone());
    }
}
