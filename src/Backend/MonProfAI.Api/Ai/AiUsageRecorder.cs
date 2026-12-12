using System.Security.Claims;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Admin;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Api.Ai;

/// <summary>
/// Saves each AI call with its cost, for whom it was made (the signed-in user of the request). It uses a scope of its
/// own, so that saving never mixes with the request's unsaved changes; failures are logged, never thrown.
/// </summary>
public sealed class AiUsageRecorder(
    IServiceScopeFactory scopes, IHttpContextAccessor http, AiPrices prices, ILogger<AiUsageRecorder> logger) : IAiUsageRecorder
{
    public async Task RecordAsync(AiUsageRecord usage)
    {
        try
        {
            var userId = Guid.TryParse(http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : (Guid?)null;
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAdminStatsRepository>().AddAiUsageAsync(new AiUsage
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                UserId = userId,
                Provider = usage.Provider,
                Model = usage.Model,
                Kind = usage.Kind,
                InputTokens = usage.InputTokens,
                CacheReadTokens = usage.CacheReadTokens,
                CacheWriteTokens = usage.CacheWriteTokens,
                OutputTokens = usage.OutputTokens,
                Characters = usage.Characters,
                CostUsd = prices.Cost(usage),
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not record the usage of an AI call ({Provider} {Model})", usage.Provider, usage.Model);
        }
    }
}
