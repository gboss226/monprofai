using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Application.UseCases.Conversations;
using MonProfAI.Application.UseCases.CoursePlans;

namespace MonProfAI.Api.Controllers;

/// <summary>The logged-in student's tutor conversations. Nobody else's are ever reachable here.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ConversationsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ConversationsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>My conversations, most recent first.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ConversationSummaryDto>>> List(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return Ok(await _mediator.Send(new ListConversationsQuery(userId), cancellationToken));
    }

    /// <summary>One of my conversations with its messages. 404 if it does not exist or is someone else's.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConversationDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var conversation = await _mediator.Send(new GetConversationQuery(userId, id), cancellationToken);
        return conversation is null
            ? NotFound(new { code = "ConversationNotFound", message = "Cette conversation est introuvable." })
            : Ok(conversation);
    }

    /// <summary>The exercises of one of my courses (hints, answers, results), for the course page and its summary.</summary>
    [HttpGet("{id:guid}/course")]
    public async Task<ActionResult<MonProfAI.Application.UseCases.Course.CourseDto>> GetCourse(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var course = await _mediator.Send(new MonProfAI.Application.UseCases.Course.GetCourseQuery(userId, id), cancellationToken);
        return course is null
            ? NotFound(new { code = "ConversationNotFound", message = "Ce cours est introuvable." })
            : Ok(course);
    }

    /// <summary>The student skips a step of his plan. 404 if the course or its plan is not his, 409 if the step cannot be skipped.</summary>
    [HttpPost("{id:guid}/plan/steps/{key}/skip")]
    public Task<ActionResult<CoursePlanDto>> SkipStep(Guid id, string key, CancellationToken cancellationToken) =>
        ChangeStepAsync(id, key, StudentPlanAction.Skip, cancellationToken);

    /// <summary>The student goes back to a step of his plan.</summary>
    [HttpPost("{id:guid}/plan/steps/{key}/goto")]
    public Task<ActionResult<CoursePlanDto>> GoToStep(Guid id, string key, CancellationToken cancellationToken) =>
        ChangeStepAsync(id, key, StudentPlanAction.GoTo, cancellationToken);

    private async Task<ActionResult<CoursePlanDto>> ChangeStepAsync(Guid id, string key, StudentPlanAction action, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        try
        {
            var plan = await _mediator.Send(new ChangePlanStepCommand(userId, id, key, action), cancellationToken);
            return plan is null
                ? NotFound(new { code = "PlanNotFound", message = "Ce cours n'a pas de plan." })
                : Ok(plan);
        }
        catch (PlanRuleException ex)
        {
            return Conflict(new { code = "PlanRule", message = char.ToUpperInvariant(ex.Message[0]) + ex.Message[1..] });
        }
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
