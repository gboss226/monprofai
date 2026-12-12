using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Api.Ai;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.PhotoDrops;

namespace MonProfAI.Api.Controllers;

/// <summary>
/// A photo of my answer taken with my phone: the computer opens a drop and shows its link in a QR code, the phone sends
/// the photo there, the computer takes it.
/// </summary>
[ApiController]
[Route("api/photo-drops")]
[Authorize]
public class PhotoDropsController : ControllerBase
{
    private const string TokenRoute = "{token:regex(^[[A-Za-z0-9_-]]{{43}}$)}";
    private readonly IMediator _mediator;

    public PhotoDropsController(IMediator mediator) => _mediator = mediator;

    [HttpPost]
    public async Task<ActionResult<PhotoDropDto>> Open(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        return Ok(await _mediator.Send(new OpenPhotoDropCommand(userId), cancellationToken));
    }

    /// <summary>204 while waiting, the photo once it has come (then the drop is closed), 404 when it is gone.</summary>
    [HttpGet(TokenRoute)]
    public async Task<IActionResult> Take(string token, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        var result = await _mediator.Send(new TakePhotoDropQuery(userId, token), cancellationToken);
        return result.State switch
        {
            PhotoDropState.Waiting => NoContent(),
            PhotoDropState.Received => File(result.Data!, result.MediaType!),
            _ => NotFound(new { code = "PhotoDropGone", message = "Ce lien a expiré. Affiche un nouveau QR code." }),
        };
    }

    /// <summary>From the phone, without logging in: the token is the key.</summary>
    [HttpPost(TokenRoute + "/photo")]
    [AllowAnonymous]
    [EnableRateLimiting(AiSetup.RateLimitPolicy)]
    [RequestSizeLimit(SendPhotoDropCommandHandler.MaxBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = SendPhotoDropCommandHandler.MaxBytes + 64 * 1024)]
    public async Task<IActionResult> Send(string token, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { code = "InvalidPhoto", message = "Prends ou choisis une photo." });
        if (file.Length > SendPhotoDropCommandHandler.MaxBytes)
            return BadRequest(new { code = "InvalidPhoto", message = "La photo dépasse 10 Mo." });
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        try
        {
            return await _mediator.Send(new SendPhotoDropCommand(token, file.FileName, file.ContentType, buffer.ToArray()), cancellationToken)
                ? NoContent()
                : NotFound(new { code = "PhotoDropGone", message = "Ce lien a expiré ou a déjà servi. Affiche un nouveau QR code sur ton ordinateur." });
        }
        catch (PhotoDropException ex)
        {
            return BadRequest(new { code = "InvalidPhoto", message = ex.Message });
        }
    }
}
