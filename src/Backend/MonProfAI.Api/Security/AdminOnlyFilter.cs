using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Api.Security;

/// <summary>
/// Lets through only an active account with the Admin role, read from the database at each request (the role is not in
/// the token, so taking it away works at once). Others get 403.
/// </summary>
public sealed class AdminOnlyFilter(IUserRepository users) : IAsyncActionFilter
{
    public const string AdminIdKey = "AdminId";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            context.Result = new UnauthorizedResult();
            return;
        }
        if (await users.GetByIdAsync(id) is not { Role: UserRole.Admin, IsActive: true })
        {
            context.Result = new ForbidResult();
            return;
        }
        context.HttpContext.Items[AdminIdKey] = id;
        await next();
    }
}

/// <summary>Accounts deleted less than <see cref="Keep"/> ago: longer than an access token lives.</summary>
public sealed class RevokedAccounts : IRevokedAccounts
{
    public static readonly TimeSpan Keep = TimeSpan.FromHours(2);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, DateTime> _deleted = new();

    public void Add(Guid userId)
    {
        _deleted[userId] = DateTime.UtcNow;
        foreach (var (id, at) in _deleted)
        {
            if (DateTime.UtcNow - at > Keep)
                _deleted.TryRemove(id, out _);
        }
    }

    public bool Contains(Guid userId) => _deleted.TryGetValue(userId, out var at) && DateTime.UtcNow - at <= Keep;
}

/// <summary>
/// Refuses a valid token whose account was deleted or deactivated, or whose sessions were closed after it was issued
/// (password reset by the admin, « déconnecter partout »). One small read of the account per request.
/// </summary>
public static class SessionCheck
{
    public static async Task<string?> RejectReasonAsync(HttpContext http, Guid userId, DateTime tokenIssuedAt)
    {
        var services = http.RequestServices;
        if (services.GetRequiredService<IRevokedAccounts>().Contains(userId))
            return "deleted";

        var db = services.GetRequiredService<MonProfAI.Infrastructure.Data.MonProfAIDbContext>();
        var account = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleOrDefaultAsync(
            db.Users.Where(u => u.Id == userId).Select(u => new { u.IsActive, u.SessionsRevokedAt }));
        // An unknown id is left to the endpoints (they answer 401/404 themselves), as before.
        if (account is null)
            return null;
        if (!account.IsActive)
            return "inactive";
        // Tokens carry their issue time to the second: compare at that precision.
        if (account.SessionsRevokedAt is { } revoked
            && tokenIssuedAt < new DateTime(revoked.Ticks - revoked.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc))
            return "revoked";
        return null;
    }
}
