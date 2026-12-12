namespace MonProfAI.Domain.Entities;

/// <summary>
/// One paid call to an AI provider (one model answer, one spoken sentence…), with what it used and what it cost.
/// The cost is computed when the call is made, with the prices of that day, so a later price change does not rewrite it.
/// </summary>
public class AiUsage
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Who the call was for, when known (the signed-in user of the request).</summary>
    public Guid? UserId { get; set; }

    /// <summary>"anthropic", "openai" or "elevenlabs".</summary>
    public string Provider { get; set; } = null!;

    /// <summary>The model that answered (after a server-side fallback, the fallback model).</summary>
    public string Model { get; set; } = null!;

    public AiUsageKind Kind { get; set; }

    /// <summary>Input tokens read at full price (cache reads and writes not included).</summary>
    public long InputTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public long CacheWriteTokens { get; set; }
    public long OutputTokens { get; set; }

    /// <summary>Characters spoken (voice).</summary>
    public long Characters { get; set; }

    /// <summary>Cost in US dollars; null when the model has no price in the configuration.</summary>
    public decimal? CostUsd { get; set; }
}

public enum AiUsageKind
{
    /// <summary>A model answer (the tutor, an exercise, a summary…).</summary>
    Chat = 0,
    /// <summary>A sentence said aloud by the tutor.</summary>
    Speech = 1,
    /// <summary>What the student said, written down.</summary>
    Transcription = 2,
}
