using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Api.Ai;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Planning;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Application.UseCases.Sessions;

namespace MonProfAI.Api.Controllers;

/// <summary>The pages of the menu: Programme, Mes séances, Mon planning.</summary>
[ApiController]
[Route("api")]
[Authorize]
public class StudentPagesController : ControllerBase
{
    private readonly IMediator _mediator;

    public StudentPagesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    private Guid? UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>The chapters of my class in my subjects, with the mastery of each notion.</summary>
    [HttpGet("programme")]
    public async Task<ActionResult<ProgrammeDto>> Programme(CancellationToken ct) =>
        UserId is { } userId ? Ok(await _mediator.Send(new GetProgrammeQuery(userId), ct)) : Unauthorized();

    /// <summary>One chapter: its course sheet, my exercises and flashcards, my teacher's course.</summary>
    [HttpGet("programme/chapters/{id:guid}")]
    public async Task<ActionResult<ChapterDetailDto>> Chapter(Guid id, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        return await _mediator.Send(new GetChapterQuery(userId, id), ct) is { } chapter ? Ok(chapter) : NotFound();
    }

    /// <summary>Writes the course sheet of a chapter (once for everyone; again with rewrite=true).</summary>
    [HttpPost("programme/chapters/{id:guid}/sheet")]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    public async Task<ActionResult<ChapterSheetBody>> WriteSheet(Guid id, [FromQuery] bool rewrite, CancellationToken ct)
    {
        try
        {
            return await _mediator.Send(new WriteChapterSheetCommand(id, rewrite), ct) is { } sheet ? Ok(new ChapterSheetBody(sheet)) : NotFound();
        }
        catch (AiServiceException ex)
        {
            return Problem(ex.StudentMessage, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>My courses with Paul, most recent first: summary, board, exercises.</summary>
    [HttpGet("sessions")]
    public async Task<ActionResult<IReadOnlyList<SessionDto>>> Sessions(CancellationToken ct) =>
        UserId is { } userId ? Ok(await _mediator.Send(new ListSessionsQuery(userId), ct)) : Unauthorized();

    /// <summary>Renames one of my sessions (an empty title gives it back its own name).</summary>
    [HttpPut("sessions/{id:guid}/title")]
    public async Task<IActionResult> RenameSession(Guid id, [FromBody] RenameSessionInput body, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        try
        {
            return await _mediator.Send(new RenameSessionCommand(userId, id, body.Title), ct) ? NoContent() : NotFound();
        }
        catch (FluentValidation.ValidationException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>The tests in my planning, from a week ago on.</summary>
    [HttpGet("planning/tests")]
    public async Task<ActionResult<IReadOnlyList<SchoolTestDto>>> Tests(CancellationToken ct) =>
        UserId is { } userId ? Ok(await _mediator.Send(new ListSchoolTestsQuery(userId), ct)) : Unauthorized();

    [HttpPost("planning/tests")]
    public async Task<ActionResult<SchoolTestDto>> AddTest([FromBody] SchoolTestBody body, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new AddSchoolTestCommand(userId, body.Date, body.Subject, body.Topic), ct));
        }
        catch (SchoolTestException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpDelete("planning/tests/{id:guid}")]
    public async Task<IActionResult> DeleteTest(Guid id, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        return await _mediator.Send(new DeleteSchoolTestCommand(userId, id), ct) ? NoContent() : NotFound();
    }

    /// <summary>His timetable: classes at school, sessions with Paul, other activities, each with its reminder.</summary>
    [HttpGet("planning/events")]
    public async Task<ActionResult<IReadOnlyList<ScheduleEventDto>>> Events(CancellationToken ct) =>
        UserId is { } userId ? Ok(await _mediator.Send(new ListScheduleQuery(userId), ct)) : Unauthorized();

    [HttpPost("planning/events")]
    public async Task<ActionResult<ScheduleEventDto>> AddEvent([FromBody] ScheduleEventInput body, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        try
        {
            return Ok(await _mediator.Send(new AddScheduleEventCommand(userId, body), ct));
        }
        catch (ScheduleException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Imports a timetable read from a calendar file (.ics) by the page.</summary>
    [HttpPost("planning/events/import")]
    public async Task<ActionResult<ScheduleImportResult>> ImportEvents([FromBody] ScheduleImportBody body, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        if (body.Events is null || body.Events.Count == 0)
            return Problem("Le fichier ne contient aucun cours.", statusCode: StatusCodes.Status400BadRequest);
        return Ok(await _mediator.Send(new ImportScheduleCommand(userId, body.Events, body.ReplaceSchool), ct));
    }

    [HttpPut("planning/events/{id:guid}")]
    public async Task<ActionResult<ScheduleEventDto>> UpdateEvent(Guid id, [FromBody] ScheduleEventInput body, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        try
        {
            return await _mediator.Send(new UpdateScheduleEventCommand(userId, id, body), ct) is { } e ? Ok(e) : NotFound();
        }
        catch (ScheduleException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpDelete("planning/events/{id:guid}")]
    public async Task<IActionResult> DeleteEvent(Guid id, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Unauthorized();
        return await _mediator.Send(new DeleteScheduleEventCommand(userId, id), ct) ? NoContent() : NotFound();
    }
}

public sealed record ChapterSheetBody(string Content);

public sealed record SchoolTestBody(DateOnly Date, string? Subject, string? Topic);

public sealed record ScheduleImportBody(IReadOnlyList<ScheduleEventInput>? Events, bool ReplaceSchool);

public record RenameSessionInput(string? Title);
