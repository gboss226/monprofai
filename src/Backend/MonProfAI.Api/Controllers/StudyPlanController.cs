using System.Security.Claims;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Api.Ai;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.StudyPlans;

namespace MonProfAI.Api.Controllers;

public sealed record SubmitDiagnosticRequest(
    IReadOnlyList<DiagnosticAnswer>? Answers, int SessionsPerWeek, int SessionMinutes, string? Goal);

/// <summary>The logged-in student's mini-diagnostic and study plan.</summary>
[ApiController]
[Route("api/study-plan")]
[Authorize]
public class StudyPlanController : ControllerBase
{
    private readonly IMediator _mediator;

    public StudyPlanController(IMediator mediator) => _mediator = mediator;

    /// <summary>My latest plan; 204 if I have none yet.</summary>
    [HttpGet]
    public async Task<ActionResult<StudyPlanDto>> Get(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        var plan = await _mediator.Send(new GetStudyPlanQuery(userId), cancellationToken);
        return plan is null ? NoContent() : Ok(plan);
    }

    /// <summary>Starts a mini-diagnostic: a few multiple-choice questions on my class's notions.</summary>
    [HttpPost("diagnostic")]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    public async Task<ActionResult<DiagnosticDto>> StartDiagnostic(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new StartDiagnosticCommand(userId), cancellationToken));
        }
        catch (ProfileRequiredException)
        {
            return Conflict(new { code = "ProfileRequired", message = "Complète d'abord ton profil (ta classe) pour faire le diagnostic." });
        }
        catch (AiServiceException ex)
        {
            return AiErrors.Result(this, ex);
        }
    }

    /// <summary>Sends my answers: they are corrected, my mastery is updated and my study plan is made.</summary>
    [HttpPost("diagnostic/{id:guid}")]
    public async Task<ActionResult<DiagnosticResultDto>> SubmitDiagnostic(
        Guid id, [FromBody] SubmitDiagnosticRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new SubmitDiagnosticCommand(
                userId, id, request.Answers ?? [], request.SessionsPerWeek, request.SessionMinutes, request.Goal), cancellationToken));
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { code = "InvalidRequest", message = ex.Errors.FirstOrDefault()?.ErrorMessage ?? ex.Message });
        }
        catch (DiagnosticNotFoundException)
        {
            return NotFound(new { code = "DiagnosticNotFound", message = "Ce diagnostic est introuvable." });
        }
        catch (DiagnosticAlreadyDoneException)
        {
            return Conflict(new { code = "DiagnosticAlreadyDone", message = "Ce diagnostic est déjà terminé." });
        }
        catch (ProfileRequiredException)
        {
            return Conflict(new { code = "ProfileRequired", message = "Complète d'abord ton profil (ta classe)." });
        }
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
