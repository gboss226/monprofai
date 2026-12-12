using System.Security.Claims;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonProfAI.Application.UseCases.StudentChapters;

namespace MonProfAI.Api.Controllers;

/// <summary>
/// « Mes chapitres » : chapters the student writes in himself, with his teacher's course material filed under them
/// (<c>POST /api/course/documents?studentChapterId=…</c>). The tutor builds a course on that material.
/// </summary>
[ApiController]
[Route("api/chapters/mine")]
[Authorize]
public class StudentChaptersController : ControllerBase
{
    private readonly IMediator _mediator;

    public StudentChaptersController(IMediator mediator) => _mediator = mediator;

    private Guid? UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StudentChapterDto>>> List(CancellationToken ct) =>
        UserId is { } userId ? Ok(await _mediator.Send(new ListStudentChaptersQuery(userId), ct)) : Unauthorized();

    [HttpPost]
    public async Task<ActionResult<StudentChapterDto>> Create([FromBody] StudentChapterInput body, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new CreateStudentChapterCommand(userId, body.Subject ?? "", body.Title ?? ""), ct));
        }
        catch (ValidationException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (StudentChapterException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Removes the chapter and the course material filed under it.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        return await _mediator.Send(new DeleteStudentChapterCommand(userId, id), ct) ? NoContent() : NotFound();
    }
}

/// <param name="Subject">A subject of the questionnaire.</param>
public record StudentChapterInput(string? Subject, string? Title);
