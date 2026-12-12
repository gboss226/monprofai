using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Admin;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Api.Controllers;

/// <summary>The administrator's pages: only accounts with the Admin role (set in the database, never at sign-up).</summary>
[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminController(IMediator mediator, IUserRepository users) : ControllerBase
{
    /// <summary>Active students, sessions per day and the cost of the AI, over the last 30 days.</summary>
    /// <param name="tzOffset">The browser's <c>Date.getTimezoneOffset()</c>, so that days are the admin's days.</param>
    [HttpGet("stats")]
    public async Task<ActionResult<AdminStatsDto>> Stats([FromQuery] int tzOffset, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var me))
            return Unauthorized();
        if (await users.GetByIdAsync(me) is not { Role: UserRole.Admin, IsActive: true })
            return Forbid();
        return Ok(await mediator.Send(new GetAdminStatsQuery(Math.Clamp(tzOffset, -14 * 60, 14 * 60)), ct));
    }
}
