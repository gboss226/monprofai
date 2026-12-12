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

/// <param name="SeenBySubject">Subject code → the chapters his class has done (empty: he does not know).</param>
public sealed record SetClassProgressRequest(Dictionary<string, List<Guid>>? SeenBySubject);

public sealed record UpdateStudyPlanRequest(List<Guid>? NotionOrder, int SessionsPerWeek, int SessionMinutes);

public sealed record SubmitDiagnosticRequest(
    IReadOnlyList<DiagnosticAnswer>? Answers, int SessionsPerWeek, int SessionMinutes, string? Goal, IReadOnlyList<string>? SubjectCodes = null);

/// <param name="SubjectCodes">The subjects of the plan (codes); none: all my subjects.</param>
public sealed record StartDiagnosticRequest(IReadOnlyList<string>? SubjectCodes);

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
    public async Task<ActionResult<DiagnosticDto>> StartDiagnostic([FromBody] StartDiagnosticRequest? request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new StartDiagnosticCommand(userId, request?.SubjectCodes), cancellationToken));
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
                userId, id, request.Answers ?? [], request.SessionsPerWeek, request.SessionMinutes, request.Goal, request.SubjectCodes), cancellationToken));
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

    /// <summary>Changes my plan (sessions moved, rhythm): this week's plan is made again at once. 204 if I have none.</summary>
    [HttpPut]
    public async Task<ActionResult<StudyPlanDto>> Update([FromBody] UpdateStudyPlanRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            var plan = await _mediator.Send(new UpdateStudyPlanCommand(
                userId, request.NotionOrder ?? new List<Guid>(), request.SessionsPerWeek, request.SessionMinutes), cancellationToken);
            return plan is null ? NoContent() : Ok(plan);
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { code = "InvalidRequest", message = ex.Errors.FirstOrDefault()?.ErrorMessage ?? ex.Message });
        }
        catch (ProfileRequiredException)
        {
            return Conflict(new { code = "ProfileRequired", message = "Complète d'abord ton profil (ta classe)." });
        }
    }

    /// <summary>My subjects, their chapters, and the ones my class has already done.</summary>
    [HttpGet("class-progress")]
    public async Task<ActionResult<ClassProgressDto>> GetClassProgress(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new GetClassProgressQuery(userId), cancellationToken));
        }
        catch (ProfileRequiredException)
        {
            return Conflict(new { code = "ProfileRequired", message = "Complète d'abord ton profil (ta classe)." });
        }
    }

    /// <summary>Sets the chapters my class has done; my study plan follows at once.</summary>
    [HttpPut("class-progress")]
    public async Task<ActionResult<ClassProgressDto>> SetClassProgress(
        [FromBody] SetClassProgressRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new SetClassProgressCommand(userId, (request.SeenBySubject ?? new Dictionary<string, List<Guid>>())
                .ToDictionary(kv => kv.Key, kv => (IReadOnlyList<Guid>)(kv.Value ?? new List<Guid>()))), cancellationToken));
        }
        catch (ProfileRequiredException)
        {
            return Conflict(new { code = "ProfileRequired", message = "Complète d'abord ton profil (ta classe)." });
        }
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
