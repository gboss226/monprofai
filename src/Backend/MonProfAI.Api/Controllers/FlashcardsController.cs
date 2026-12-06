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

    /// <summary>
    /// My answer to a card before I turn it over: typed (<c>answer</c>), and/or a <c>file</c> (the capture of my sheet,
    /// a photo, or a PDF, Word or text file). Paul says whether it is right; nothing is kept.
    /// </summary>
    [HttpPost("{id:guid}/check")]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    [RequestSizeLimit(CheckFlashcardAnswerCommandHandler.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = CheckFlashcardAnswerCommandHandler.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<FlashcardCheckDto>> Check(Guid id, [FromForm] string? answer, IFormFile? file, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        byte[]? content = null;
        if (file is { Length: > 0 })
        {
            if (file.Length > CheckFlashcardAnswerCommandHandler.MaxFileBytes)
                return BadRequest(new { code = "InvalidAnswer", message = "Le fichier dépasse 10 Mo." });
            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
        }
        try
        {
            return Ok(await _mediator.Send(
                new CheckFlashcardAnswerCommand(userId, id, answer, file?.FileName, file?.ContentType, content), cancellationToken));
        }
        catch (FlashcardNotFoundException)
        {
            return NotFound(new { code = "FlashcardNotFound", message = "Cette carte est introuvable." });
        }
        catch (FlashcardAnswerException ex)
        {
            return BadRequest(new { code = "InvalidAnswer", message = ex.Message });
        }
        catch (MonProfAI.Application.UseCases.CourseDocuments.CourseDocumentException ex)
        {
            return BadRequest(new { code = "InvalidAnswer", message = ex.Message });
        }
        catch (AiServiceException ex)
        {
            return AiErrors.Result(this, ex);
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
