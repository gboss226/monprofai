using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Application.UseCases.Parents;

namespace MonProfAI.Api.Controllers;

public sealed record AddChildRequest(string? Code);

/// <summary>The parents' side (the children they follow, read only) and the student's side (his code, who follows him).</summary>
[ApiController]
[Route("api")]
[Authorize]
public class ParentsController : ControllerBase
{
    /// <summary>Typing codes: a few tries per quarter of an hour, so that nobody can go through them all.</summary>
    public const string CodeRateLimitPolicy = "parent-code";

    private readonly IMediator _mediator;

    public ParentsController(IMediator mediator) => _mediator = mediator;

    // ---------- The student ----------

    /// <summary>Who follows me, and my current code.</summary>
    [HttpGet("my-parents")]
    public async Task<ActionResult<MyParentsDto>> MyParents(CancellationToken ct) =>
        TryGetUserId(out var me) ? Ok(await _mediator.Send(new GetMyParentsQuery(me), ct)) : Unauthorized();

    /// <summary>A new code to give to a parent; the previous one stops working.</summary>
    [HttpPost("my-parents/invite")]
    public async Task<ActionResult<InviteDto>> Invite(CancellationToken ct)
    {
        if (!TryGetUserId(out var me))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new CreateInviteCommand(me), ct));
        }
        catch (ParentLinkException ex)
        {
            return Conflict(new { code = ex.Code, message = ex.Message });
        }
    }

    [HttpDelete("my-parents/invite")]
    public async Task<IActionResult> CancelInvite(CancellationToken ct)
    {
        if (!TryGetUserId(out var me))
            return Unauthorized();
        await _mediator.Send(new CancelInviteCommand(me), ct);
        return NoContent();
    }

    /// <summary>This parent no longer follows me.</summary>
    [HttpDelete("my-parents/{parentId:guid}")]
    public async Task<IActionResult> RemoveParent(Guid parentId, CancellationToken ct)
    {
        if (!TryGetUserId(out var me))
            return Unauthorized();
        return await _mediator.Send(new UnlinkCommand(parentId, me), ct) ? NoContent() : NotFound();
    }

    // ---------- The parent ----------

    [HttpGet("parent/children")]
    public async Task<ActionResult<IReadOnlyList<ChildDto>>> Children(CancellationToken ct) =>
        TryGetUserId(out var me) ? Ok(await _mediator.Send(new ListChildrenQuery(me), ct)) : Unauthorized();

    /// <summary>Follows a child with the code he gave.</summary>
    [HttpPost("parent/children")]
    [EnableRateLimiting(CodeRateLimitPolicy)]
    public async Task<IActionResult> AddChild([FromBody] AddChildRequest request, CancellationToken ct)
    {
        if (!TryGetUserId(out var me))
            return Unauthorized();
        try
        {
            return Ok(new { id = await _mediator.Send(new AddChildCommand(me, request.Code), ct) });
        }
        catch (ParentLinkException ex)
        {
            return BadRequest(new { code = ex.Code, message = ex.Message });
        }
    }

    [HttpDelete("parent/children/{childId:guid}")]
    public async Task<IActionResult> RemoveChild(Guid childId, CancellationToken ct)
    {
        if (!TryGetUserId(out var me))
            return Unauthorized();
        return await _mediator.Send(new UnlinkCommand(me, childId), ct) ? NoContent() : NotFound();
    }

    [HttpGet("parent/children/{childId:guid}")]
    public Task<IActionResult> Overview(Guid childId, [FromQuery] int tzOffset, CancellationToken ct) =>
        Read(me => new GetChildOverviewQuery(me, childId, tzOffset), ct);

    [HttpGet("parent/children/{childId:guid}/programme")]
    public Task<IActionResult> Programme(Guid childId, CancellationToken ct) =>
        Read(me => new GetChildProgrammeQuery(me, childId), ct);

    [HttpGet("parent/children/{childId:guid}/sessions")]
    public Task<IActionResult> Sessions(Guid childId, CancellationToken ct) =>
        Read(me => new ListChildSessionsQuery(me, childId), ct);

    /// <summary>404 when the child is not one of mine, as for a child that does not exist.</summary>
    private async Task<IActionResult> Read<T>(Func<Guid, IRequest<T?>> query, CancellationToken ct) where T : class
    {
        if (!TryGetUserId(out var me))
            return Unauthorized();
        return await _mediator.Send(query(me), ct) is { } result
            ? Ok(result)
            : NotFound(new { code = "ChildNotFound", message = "Tu ne suis pas cet enfant." });
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
