using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Application.UseCases.Home;

namespace MonProfAI.Api.Controllers;

/// <summary>The home page of the logged-in student.</summary>
[ApiController]
[Route("api/home")]
[Authorize]
public class HomeController : ControllerBase
{
    private readonly IMediator _mediator;

    public HomeController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// What to take up, what to do today, the week, the programme. <paramref name="tzOffset"/> is the browser's
    /// <c>Date.getTimezoneOffset()</c>, so that "today" is the student's day.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<HomeDto>> Get([FromQuery] int tzOffset, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        return Ok(await _mediator.Send(new GetHomeQuery(userId, tzOffset), cancellationToken));
    }
}
