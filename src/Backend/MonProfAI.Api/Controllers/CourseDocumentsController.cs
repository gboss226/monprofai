using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Api.Ai;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CourseDocuments;

namespace MonProfAI.Api.Controllers;

/// <summary>
/// The teacher's course material a student joins to a course. Upload it here, then send its id with the next
/// message (<c>documentIds</c> of <c>POST /api/tutor/ask</c>). Only its text is kept.
/// </summary>
[ApiController]
[Route("api/course/documents")]
[Authorize]
public class CourseDocumentsController : ControllerBase
{
    private readonly IMediator _mediator;

    public CourseDocumentsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// A PDF, a Word file, a text file or a photo of the course (10 MB at most). With <paramref name="chapterId"/> (a
    /// chapter of the programme) or <paramref name="studentChapterId"/> (one of his own), it is filed under that chapter
    /// and every course on it uses it; otherwise it is joined to a course by the next message.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    [RequestSizeLimit(CourseDocumentRules.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = CourseDocumentRules.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<CourseDocumentDto>> Upload(
        IFormFile? file, [FromQuery] Guid? chapterId, [FromQuery] Guid? studentChapterId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        if (file is null || file.Length == 0)
            return Problem("Choisis un fichier.", statusCode: StatusCodes.Status400BadRequest);
        if (file.Length > CourseDocumentRules.MaxFileBytes)
            return Problem("Le fichier dépasse 10 Mo. Envoie seulement les pages du chapitre.", statusCode: StatusCodes.Status400BadRequest);

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        try
        {
            return Ok(await _mediator.Send(
                new UploadCourseDocumentCommand(userId, file.FileName, file.ContentType, buffer.ToArray(), chapterId, studentChapterId), cancellationToken));
        }
        catch (CourseDocumentException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (AiServiceException ex)
        {
            return Problem(ex.StudentMessage, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>Removes a document and its text.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        return await _mediator.Send(new DeleteCourseDocumentCommand(userId, id), cancellationToken) ? NoContent() : NotFound();
    }
}
