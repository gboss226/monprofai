using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Application.UseCases.Notions;

namespace MonProfAI.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public NotionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// The subjects of the student (onboarding questionnaire), their chapters per school level up to his class, and
    /// the notions of each chapter.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SubjectDto>>> GetReferential(CancellationToken cancellationToken)
    {
        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        return Ok(await _mediator.Send(new GetNotionReferentialQuery(userId), cancellationToken));
    }
}
