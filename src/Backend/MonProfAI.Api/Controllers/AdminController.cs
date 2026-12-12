using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Api.Security;
using MonProfAI.Application.UseCases.Admin;
using MonProfAI.Application.UseCases.Admin.Users;

namespace MonProfAI.Api.Controllers;

public sealed record AdminUpdateUserRequest(string? FullName, string? Email);

public sealed record AdminPasswordRequest(string? Password);

public sealed record AdminCreateUserRequest(string? Email, string? FullName, string? Role, string? Password);

/// <summary>
/// The administrator's pages: only active accounts with the Admin role (set in the database, never at sign-up).
/// Every change to an account is written in the journal.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize]
[ServiceFilter(typeof(AdminOnlyFilter))]
public class AdminController(IMediator mediator) : ControllerBase
{
    private Guid AdminId => (Guid)HttpContext.Items[AdminOnlyFilter.AdminIdKey]!;

    /// <summary>Active students, sessions per day and the cost of the AI, over the last 30 days.</summary>
    /// <param name="tzOffset">The browser's <c>Date.getTimezoneOffset()</c>, so that days are the admin's days.</param>
    [HttpGet("stats")]
    public async Task<ActionResult<AdminStatsDto>> Stats([FromQuery] int tzOffset, CancellationToken ct) =>
        Ok(await mediator.Send(new GetAdminStatsQuery(Math.Clamp(tzOffset, -14 * 60, 14 * 60)), ct));

    // ---------- Accounts ----------

    /// <param name="role">Student, Parent, Admin or Teacher; all when empty.</param>
    /// <param name="status">active or inactive; all when empty.</param>
    [HttpGet("users")]
    public async Task<ActionResult<AdminUserPageDto>> ListUsers(
        [FromQuery] string? search, [FromQuery] string? role, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        Ok(await mediator.Send(new ListAdminUsersQuery(search, role, status, page, pageSize), ct));

    [HttpGet("users/{id:guid}")]
    public async Task<ActionResult<AdminUserDetailDto>> GetUser(Guid id, CancellationToken ct) =>
        await mediator.Send(new GetAdminUserQuery(id), ct) is { } user ? Ok(user) : NotFound();

    /// <summary>Creates a student or parent account; the password (chosen or temporary) is returned once.</summary>
    [HttpPost("users")]
    public Task<ActionResult> Create([FromBody] AdminCreateUserRequest request, CancellationToken ct) =>
        Run(async () => Ok(await mediator.Send(
            new CreateAdminUserCommand(AdminId, request.Email ?? "", request.FullName ?? "", request.Role ?? "", Blank(request.Password)), ct)));

    [HttpPatch("users/{id:guid}")]
    public Task<ActionResult> Update(Guid id, [FromBody] AdminUpdateUserRequest request, CancellationToken ct) =>
        Run(async () => await mediator.Send(new UpdateAdminUserCommand(AdminId, id, request.FullName, request.Email), ct)
            ? NoContent() : NotFound());

    /// <summary>Sets a new password (or a temporary one when none is given) and closes the account's sessions.</summary>
    [HttpPost("users/{id:guid}/password")]
    public Task<ActionResult> Password(Guid id, [FromBody] AdminPasswordRequest request, CancellationToken ct) =>
        Run(async () => await mediator.Send(new ResetUserPasswordCommand(AdminId, id, Blank(request.Password)), ct) is { } password
            ? Ok(new { password })
            : NotFound());

    [HttpPost("users/{id:guid}/deactivate")]
    public Task<ActionResult> Deactivate(Guid id, CancellationToken ct) =>
        Run(async () => await mediator.Send(new SetUserActiveCommand(AdminId, id, false), ct) ? NoContent() : NotFound());

    [HttpPost("users/{id:guid}/activate")]
    public Task<ActionResult> Activate(Guid id, CancellationToken ct) =>
        Run(async () => await mediator.Send(new SetUserActiveCommand(AdminId, id, true), ct) ? NoContent() : NotFound());

    /// <summary>Signs the account out everywhere: its open sessions stop working.</summary>
    [HttpPost("users/{id:guid}/revoke-sessions")]
    public Task<ActionResult> RevokeSessions(Guid id, CancellationToken ct) =>
        Run(async () => await mediator.Send(new RevokeUserSessionsCommand(AdminId, id), ct) ? NoContent() : NotFound());

    /// <summary>Deletes the account and all its data, for good.</summary>
    [HttpDelete("users/{id:guid}")]
    public Task<ActionResult> Delete(Guid id, CancellationToken ct) =>
        Run(async () => await mediator.Send(new DeleteAdminUserCommand(AdminId, id), ct) ? NoContent() : NotFound());

    /// <summary>The latest actions of the administrators, newest first.</summary>
    [HttpGet("journal")]
    public async Task<ActionResult<IReadOnlyList<AdminAuditDto>>> Journal([FromQuery] int take = 100, CancellationToken ct = default) =>
        Ok(await mediator.Send(new ListAdminJournalQuery(take), ct));

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private async Task<ActionResult> Run(Func<Task<ActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (AdminUserException ex)
        {
            var status = ex.Code is "EmailTaken" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
            return StatusCode(status, new { code = ex.Code, message = ex.Message });
        }
    }
}
