using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Application.UseCases.KnowledgeGraph;

namespace MonProfAI.Api.Controllers;

/// <summary>The prerequisite graph seen from the student: the older gaps that hold him back.</summary>
[ApiController]
[Route("api/knowledge-graph")]
[Authorize]
public class KnowledgeGraphController(IMediator mediator) : ControllerBase
{
    /// <summary>His gaps, the most blocking first; or the one behind a notion.</summary>
    [HttpGet("gaps")]
    public async Task<ActionResult<IReadOnlyList<KnowledgeGapDto>>> Gaps([FromQuery] Guid? notionId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        return Ok(await mediator.Send(new GetKnowledgeGapsQuery(userId, notionId), cancellationToken));
    }
}
