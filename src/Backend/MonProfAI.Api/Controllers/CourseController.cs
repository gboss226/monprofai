using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Application.UseCases.CoursePlans;

namespace MonProfAI.Api.Controllers;

/// <summary>What the course page needs outside one course.</summary>
[ApiController]
[Route("api/course")]
[Authorize]
public class CourseController : ControllerBase
{
    private readonly IMediator _mediator;

    public CourseController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Three ideas from my progression, shown while a course has no plan yet.</summary>
    [HttpGet("suggestions")]
    public async Task<ActionResult<IReadOnlyList<CourseSuggestionDto>>> Suggestions(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        return Ok(await _mediator.Send(new GetCourseSuggestionsQuery(userId), cancellationToken));
    }
}
