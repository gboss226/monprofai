using System.Security.Claims;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Api.Ai;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.LevelChecks;

namespace MonProfAI.Api.Controllers;

/// <param name="Subject">A subject (its code or its name), for the whole subject.</param>
/// <param name="ChapterId">A chapter of the programme, instead of a subject.</param>
public sealed record StartLevelCheckRequest(string? Subject, Guid? ChapterId);

/// <param name="Choice">For a qcm: the index chosen, -1 for « je ne sais pas ».</param>
/// <param name="Text">For a short answer; empty for « je ne sais pas ».</param>
public sealed record AnswerLevelCheckRequest(Guid QuestionId, int? Choice, string? Text);

/// <summary>Diagnostics of a subject or a chapter: adaptive questions, then the level of each notion.</summary>
[ApiController]
[Route("api/level-checks")]
[Authorize]
public class LevelChecksController : ControllerBase
{
    private readonly IMediator _mediator;

    public LevelChecksController(IMediator mediator) => _mediator = mediator;

    /// <summary>Starts a diagnostic and gives its first question.</summary>
    [HttpPost]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    public async Task<ActionResult<LevelCheckDto>> Start([FromBody] StartLevelCheckRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        if (request.ChapterId is null && string.IsNullOrWhiteSpace(request.Subject))
            return BadRequest(new { code = "InvalidRequest", message = "Choisis une matière ou un chapitre." });
        try
        {
            return Ok(await _mediator.Send(new StartLevelCheckCommand(userId, request.Subject, request.ChapterId), cancellationToken));
        }
        catch (LevelCheckScopeException ex)
        {
            return UnprocessableEntity(new { code = "NothingToTest", message = ex.Message });
        }
        catch (AiServiceException ex)
        {
            return AiErrors.Result(this, ex);
        }
    }

    /// <summary>The question to answer, or the result once it is over.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LevelCheckDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        return await _mediator.Send(new GetLevelCheckQuery(userId, id), cancellationToken) is { } check
            ? Ok(check)
            : NotFound(new { code = "LevelCheckNotFound", message = "Ce diagnostic est introuvable." });
    }

    /// <summary>Answers the question asked: gives the next one, or the result.</summary>
    [HttpPost("{id:guid}/answers")]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    public async Task<ActionResult<LevelCheckDto>> Answer(Guid id, [FromBody] AnswerLevelCheckRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(
                new AnswerLevelCheckCommand(userId, id, request.QuestionId, request.Choice, request.Text), cancellationToken));
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { code = "InvalidRequest", message = ex.Errors.FirstOrDefault()?.ErrorMessage ?? ex.Message });
        }
        catch (LevelCheckNotFoundException)
        {
            return NotFound(new { code = "LevelCheckNotFound", message = "Ce diagnostic est introuvable." });
        }
        catch (LevelCheckQuestionException ex)
        {
            return Conflict(new { code = "NotTheQuestion", message = ex.Message });
        }
        catch (AiServiceException ex)
        {
            return AiErrors.Result(this, ex);
        }
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
