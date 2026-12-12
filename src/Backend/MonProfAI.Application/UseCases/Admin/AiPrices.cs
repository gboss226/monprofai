using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Admin;

/// <summary>Price of one model, in US dollars per million tokens (or per million characters for a voice).</summary>
public sealed class ModelPrice
{
    public decimal Input { get; set; }
    public decimal Output { get; set; }
    public decimal CacheRead { get; set; }
    public decimal CacheWrite { get; set; }

    /// <summary>Voices: dollars per million characters spoken.</summary>
    public decimal Characters { get; set; }
}

/// <summary>
/// Prices of the models, from the "Ai:Prices" configuration section (keyed by model id, case ignored), on top of the
/// defaults below. A model without a price is still counted, with no cost: the page says how many calls had none.
/// </summary>
public sealed class AiPrices
{
    public const string SectionName = "Ai:Prices";

    /// <summary>
    /// Anthropic list prices of the tutor's model (Opus 5.5) and of Sonnet 5.5. Cache writes (5 minutes) cost 1.25 × the
    /// input price. Other models (OpenAI, the voices) get their price from the configuration.
    /// </summary>
    public static IReadOnlyDictionary<string, ModelPrice> Defaults { get; } = new Dictionary<string, ModelPrice>(StringComparer.OrdinalIgnoreCase)
    {
        ["claude-opus-5-5"] = new() { Input = 4m, Output = 20m, CacheRead = 0.20m, CacheWrite = 5m },
        ["claude-sonnet-5-5"] = new() { Input = 2m, Output = 10m, CacheRead = 0.10m, CacheWrite = 2.5m },
    };

    private readonly Dictionary<string, ModelPrice> _prices;

    public AiPrices(IReadOnlyDictionary<string, ModelPrice>? configured = null)
    {
        _prices = new Dictionary<string, ModelPrice>(Defaults, StringComparer.OrdinalIgnoreCase);
        foreach (var (model, price) in configured ?? new Dictionary<string, ModelPrice>())
            _prices[model] = price;
    }

    /// <summary>Cost of one call in dollars, or null when its model has no price.</summary>
    public decimal? Cost(AiUsageRecord usage)
    {
        if (!_prices.TryGetValue(usage.Model, out var price))
            return null;

        const decimal million = 1_000_000m;
        return usage.Kind == AiUsageKind.Chat
            ? (usage.InputTokens * price.Input
               + usage.CacheReadTokens * price.CacheRead
               + usage.CacheWriteTokens * price.CacheWrite
               + usage.OutputTokens * price.Output) / million
            : usage.Characters * price.Characters / million
              + (usage.InputTokens * price.Input + usage.OutputTokens * price.Output) / million;
    }
}
