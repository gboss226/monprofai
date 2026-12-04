using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Api.Ai;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Flashcards;

namespace MonProfAI.Api.Controllers;

public sealed record GenerateFlashcardsRequest(Guid NotionId, bool Regenerate = false);

public sealed record ReviewFlashcardRequest(bool Known);

/// <summary>The logged-in student's revision cards.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FlashcardsController : ControllerBase
{
    private readonly IMediator _mediator;

    public FlashcardsController(IMediator mediator) => _mediator = mediator;

    /// <summary>My cards, on one notion (<c>?notionId=</c>) or on all of them.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FlashcardDto>>> List([FromQuery] Guid? notionId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        return Ok(await _mediator.Send(new ListFlashcardsQuery(userId, notionId), cancellationToken));
    }

    /// <summary>Makes my deck on a notion with the model (or returns the existing one, unless <c>regenerate</c>).</summary>
    [HttpPost("generate")]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    public async Task<ActionResult<IReadOnlyList<FlashcardDto>>> Generate(
        [FromBody] GenerateFlashcardsRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new GenerateFlashcardsCommand(userId, request.NotionId, request.Regenerate), cancellationToken));
        }
        catch (NotionNotFoundException)
        {
            return NotFound(new { code = "NotionNotFound", message = "Cette notion est introuvable." });
        }
        catch (AiServiceException ex)
        {
            return AiErrors.Result(this, ex);
        }
    }

    /// <summary>I knew this card (or not): it moves to its next Leitner box.</summary>
    [HttpPost("{id:guid}/review")]
    public async Task<ActionResult<FlashcardDto>> Review(Guid id, [FromBody] ReviewFlashcardRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new ReviewFlashcardCommand(userId, id, request.Known), cancellationToken));
        }
        catch (FlashcardNotFoundException)
        {
            return NotFound(new { code = "FlashcardNotFound", message = "Cette carte est introuvable." });
        }
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}

/// <summary>The HTTP answer to a model failure, shared by the controllers that call it.</summary>
public static class AiErrors
{
    public static ObjectResult Result(ControllerBase controller, AiServiceException ex) => controller.StatusCode(
        ex.Kind switch
        {
            AiErrorKind.Timeout => StatusCodes.Status504GatewayTimeout,
            AiErrorKind.InvalidResponse => StatusCodes.Status502BadGateway,
            AiErrorKind.Refused => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status503ServiceUnavailable,
        },
        new { code = ex.Kind.ToString(), message = ex.StudentMessage });
}
