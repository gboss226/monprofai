using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>What one call to an AI provider used, as the provider reported it.</summary>
/// <param name="InputTokens">Input tokens at full price, cache reads and writes not included.</param>
public sealed record AiUsageRecord(
    string Provider,
    string Model,
    AiUsageKind Kind,
    long InputTokens = 0,
    long CacheReadTokens = 0,
    long CacheWriteTokens = 0,
    long OutputTokens = 0,
    long Characters = 0);

/// <summary>
/// Keeps what each AI call used and cost, for the administrator's statistics. Implementations never throw:
/// a failure to record must not break the student's answer.
/// </summary>
public interface IAiUsageRecorder
{
    Task RecordAsync(AiUsageRecord usage);
}

/// <summary>Records nothing (tests, tools).</summary>
public sealed class NullAiUsageRecorder : IAiUsageRecorder
{
    public static readonly NullAiUsageRecorder Instance = new();

    public Task RecordAsync(AiUsageRecord usage) => Task.CompletedTask;
}
