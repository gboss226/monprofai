using System.Text;
using System.Text.Json;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Common;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Flashcards;

public sealed class NotionNotFoundException : Exception
{
    public NotionNotFoundException() : base("Notion not found") { }
}

public sealed class FlashcardNotFoundException : Exception
{
    public FlashcardNotFoundException() : base("Flashcard not found") { }
}

/// <param name="Kind">definition, formule, methode, exemple or piege.</param>
public sealed record FlashcardDto(
    Guid Id, Guid NotionId, string NotionTitle, string Front, string Back, string Kind, int Order, int Box, DateTime DueAt)
{
    public static FlashcardDto From(Flashcard f) =>
        new(f.Id, f.NotionId, f.Notion.Title, f.Front, f.Back, FlashcardRules.KindName(f.Kind), f.Order, f.Box, f.DueAt);
}

/// <summary>Deck rules: kinds, sizes and the Leitner boxes. Pure, so that they can be tested and tuned.</summary>
public static class FlashcardRules
{
    public const int MinCards = 4;
    public const int MaxCards = 14;
    public const int MaxFront = 300;
    public const int MaxBack = 700;
    public const int MaxBox = 5;

    /// <summary>Days before a card comes back, by box (index 1 to 5).</summary>
    private static readonly int[] IntervalDays = { 0, 0, 1, 3, 7, 14 };

    public static string KindName(FlashcardKind kind) => kind switch
    {
        FlashcardKind.Definition => "definition",
        FlashcardKind.Formula => "formule",
        FlashcardKind.Method => "methode",
        FlashcardKind.Example => "exemple",
        _ => "piege",
    };

    public static FlashcardKind? ParseKind(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "definition" or "définition" => FlashcardKind.Definition,
        "formule" => FlashcardKind.Formula,
        "methode" or "méthode" => FlashcardKind.Method,
        "exemple" => FlashcardKind.Example,
        "piege" or "piège" => FlashcardKind.Pitfall,
        _ => null,
    };

    /// <summary>A known card goes up one box and comes back later; a forgotten one goes back to box 1, due now.</summary>
    public static (int Box, DateTime DueAt) Review(int box, bool known, DateTime now)
    {
        var next = known ? Math.Min(MaxBox, Math.Max(1, box) + 1) : 1;
        return (next, now.AddDays(IntervalDays[next]));
    }
}

// ---------- List ----------

/// <summary>The student's cards, on one notion or on all of them.</summary>
public sealed record ListFlashcardsQuery(Guid UserId, Guid? NotionId) : IRequest<IReadOnlyList<FlashcardDto>>;

public class ListFlashcardsQueryHandler : IRequestHandler<ListFlashcardsQuery, IReadOnlyList<FlashcardDto>>
{
    private readonly IFlashcardRepository _cards;
    private readonly INotionRepository? _notions;
    private readonly ILearnerProfileRepository? _profiles;

    public ListFlashcardsQueryHandler(IFlashcardRepository cards, INotionRepository? notions = null, ILearnerProfileRepository? profiles = null)
    {
        _cards = cards;
        _notions = notions;
        _profiles = profiles;
    }

    public async Task<IReadOnlyList<FlashcardDto>> Handle(ListFlashcardsQuery request, CancellationToken cancellationToken)
    {
        var cards = await _cards.ListAsync(request.UserId, request.NotionId, cancellationToken);
        // In a subject's space: only the cards of its notions.
        if (SubjectFocus.Current is not null && _notions is not null && _profiles is not null
            && await _profiles.GetByUserIdAsync(request.UserId) is { } profile && SubjectFocus.For(profile) is not null)
        {
            var subjects = (await _notions.GetReferentialAsync(cancellationToken))
                .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => (n.Id, s.Code))))
                .ToDictionary(x => x.Id, x => x.Code);
            cards = cards.Where(c => SubjectFocus.Includes(profile, null, subjects.TryGetValue(c.NotionId, out var code) ? code : null)).ToList();
        }
        return cards.Select(FlashcardDto.From).ToList();
    }
}

// ---------- Generate ----------

/// <summary>
/// Makes the student's deck on a notion with the model (definitions, formulas, method, example, a classic trap),
/// adapted to his class and to his mistakes. An existing deck is returned as is, unless <paramref name="Regenerate"/>.
/// </summary>
/// <exception cref="NotionNotFoundException">Unknown notion.</exception>
/// <exception cref="AiServiceException">The model failed or gave too few usable cards.</exception>
public sealed record GenerateFlashcardsCommand(Guid UserId, Guid NotionId, bool Regenerate) : IRequest<IReadOnlyList<FlashcardDto>>;

public class GenerateFlashcardsCommandHandler : IRequestHandler<GenerateFlashcardsCommand, IReadOnlyList<FlashcardDto>>
{
    private const string SystemPrompt =
        "Tu es un professeur de mathématiques français qui prépare des fiches de révision (flashcards) de grande qualité. " +
        "Tu réponds uniquement par un tableau JSON, sans aucun autre texte.";

    private readonly IFlashcardRepository _cards;
    private readonly INotionRepository _notions;
    private readonly IExerciseRepository _exercises;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IAiChatService _ai;

    public GenerateFlashcardsCommandHandler(
        IFlashcardRepository cards, INotionRepository notions, IExerciseRepository exercises,
        ILearnerProfileRepository profiles, IAiChatService ai)
    {
        _cards = cards;
        _notions = notions;
        _exercises = exercises;
        _profiles = profiles;
        _ai = ai;
    }

    public async Task<IReadOnlyList<FlashcardDto>> Handle(GenerateFlashcardsCommand request, CancellationToken cancellationToken)
    {
        var notion = await _notions.GetByIdAsync(request.NotionId, cancellationToken) ?? throw new NotionNotFoundException();
        if (!request.Regenerate)
        {
            var existing = await _cards.ListAsync(request.UserId, notion.Id, cancellationToken);
            if (existing.Count > 0)
                return existing.Select(FlashcardDto.From).ToList();
        }

        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        var mistakes = (await _exercises.ListRecentDifficultiesAsync(request.UserId, 30, cancellationToken))
            .Where(a => a.DifficultyNotionId == notion.Id)
            .Select(a => a.Feedback)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Take(5)
            .ToList();

        var answer = await AiJson.AskAsync(_ai, SystemPrompt, BuildPrompt(notion, profile?.SchoolLevel, mistakes), JsonValueKind.Array, cancellationToken);
        var now = DateTime.UtcNow;
        var cards = Parse(answer)
            .Select((c, i) => new Flashcard
            {
                UserId = request.UserId, NotionId = notion.Id, Front = c.Front, Back = c.Back, Kind = c.Kind,
                Order = i + 1, Box = 1, DueAt = now, CreatedAt = now,
            })
            .ToList();
        if (cards.Count < FlashcardRules.MinCards)
            throw new AiServiceException(AiErrorKind.InvalidResponse);

        await _cards.ReplaceDeckAsync(request.UserId, notion.Id, cards, cancellationToken);
        foreach (var card in cards)
            card.Notion = notion;
        return cards.Select(FlashcardDto.From).ToList();
    }

    public static string BuildPrompt(Notion notion, SchoolLevel? level, IReadOnlyList<string> mistakes)
    {
        var sb = new StringBuilder();
        sb.Append($"Notion : « {notion.Title} » (chapitre « {notion.Chapter.Title} », programme de {TutorPromptBuilder.LevelLabel(notion.Chapter.SchoolLevel)}).\n");
        if (!string.IsNullOrWhiteSpace(notion.ShortDescription))
            sb.Append($"Description : {notion.ShortDescription}\n");
        if (level is { } l)
            sb.Append($"L'élève est en {TutorPromptBuilder.LevelLabel(l)}.\n");
        if (mistakes.Count > 0)
        {
            sb.Append("Erreurs qu'il a faites récemment sur cette notion (fais au moins une carte « piege » dessus) :\n");
            foreach (var m in mistakes)
                sb.Append("- ").Append(m.ReplaceLineEndings(" ")).Append('\n');
        }
        sb.Append($$"""

            Fais 8 à 12 flashcards sur cette notion, au niveau du programme, pour réviser seul.
            - Une seule idée par carte. Le recto est une vraie question courte (« Comment… ? », « Que vaut… ? », « Quelle erreur… ? »), jamais un simple titre.
            - Le verso répond précisément et brièvement (une à trois lignes), avec si besoin un mini-exemple chiffré.
            - Couvre : les définitions, les formules et propriétés à connaître, la méthode type, un ou deux exemples, et au moins un piège classique.
            - Formules en LaTeX entre $...$ (jamais de $$). Pas de Markdown lourd : au plus du **gras**.
            - Recto : {{FlashcardRules.MaxFront}} caractères au plus ; verso : {{FlashcardRules.MaxBack}} au plus.

            Réponds uniquement par un tableau JSON de la forme :
            [{"type":"definition|formule|methode|exemple|piege","recto":"...","verso":"..."}]
            """);
        return sb.ToString();
    }

    /// <summary>The usable cards of the model's answer, in order: complete, of a known kind, not repeated.</summary>
    public static IReadOnlyList<(FlashcardKind Kind, string Front, string Back)> Parse(JsonElement array)
    {
        var cards = new List<(FlashcardKind, string, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in array.EnumerateArray())
        {
            var front = AiJson.String(item, "recto", FlashcardRules.MaxFront);
            var back = AiJson.String(item, "verso", FlashcardRules.MaxBack);
            if (front is null || back is null || !seen.Add(front))
                continue;
            var kind = FlashcardRules.ParseKind(AiJson.String(item, "type", 20)) ?? FlashcardKind.Definition;
            cards.Add((kind, front, back));
            if (cards.Count == FlashcardRules.MaxCards)
                break;
        }
        return cards;
    }
}

// ---------- Review ----------

/// <summary>Records that the student knew a card or not, and returns it with its new box and date.</summary>
/// <exception cref="FlashcardNotFoundException">Not one of the student's cards.</exception>
public sealed record ReviewFlashcardCommand(Guid UserId, Guid CardId, bool Known) : IRequest<FlashcardDto>;

public class ReviewFlashcardCommandHandler : IRequestHandler<ReviewFlashcardCommand, FlashcardDto>
{
    private readonly IFlashcardRepository _cards;
    private readonly INotionRepository _notions;

    public ReviewFlashcardCommandHandler(IFlashcardRepository cards, INotionRepository notions)
    {
        _cards = cards;
        _notions = notions;
    }

    public async Task<FlashcardDto> Handle(ReviewFlashcardCommand request, CancellationToken cancellationToken)
    {
        var card = await _cards.GetOwnedAsync(request.CardId, request.UserId, cancellationToken) ?? throw new FlashcardNotFoundException();
        var now = DateTime.UtcNow;
        (card.Box, card.DueAt) = FlashcardRules.Review(card.Box, request.Known, now);
        card.LastReviewedAt = now;
        await _cards.SaveAsync(cancellationToken);
        card.Notion ??= (await _notions.GetByIdAsync(card.NotionId, cancellationToken))!;
        return FlashcardDto.From(card);
    }
}
