using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Api.Ai;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Voice;

namespace MonProfAI.Api.Controllers;

/// <summary>
/// The tutor's voice through the server's speech service, so that its key never reaches the browser.
/// Audio passes through and is not stored. Without a speech service, <c>status</c> says so and the page keeps
/// the browser's own voice.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class VoiceController(IMediator mediator) : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<VoiceStatusDto>> Status(CancellationToken cancellationToken) =>
        new VoiceStatusDto(await mediator.Send(new GetVoiceStatusQuery(), cancellationToken));

    /// <summary>One sentence of the tutor, as MP3.</summary>
    [HttpPost("speech")]
    [EnableRateLimiting(AiSetup.VoiceRateLimitPolicy)]
    public async Task<IActionResult> Speech([FromBody] SpeechRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var audio = await mediator.Send(new SpeakTextQuery(request.Text ?? string.Empty), cancellationToken);
            Response.Headers.CacheControl = "no-store";
            return File(audio, "audio/mpeg");
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { code = "InvalidRequest", message = ex.Message });
        }
        catch (AiServiceException ex)
        {
            return AiError(ex);
        }
    }

    /// <summary>What the student said (an audio recording, as a form file named "audio"), written down.</summary>
    [HttpPost("transcription")]
    [EnableRateLimiting(AiSetup.VoiceRateLimitPolicy)]
    [RequestSizeLimit(TranscribeSpeechCommand.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<SpokenTextDto>> Transcription(IFormFile? audio, CancellationToken cancellationToken)
    {
        if (audio is null)
            return BadRequest(new { code = "InvalidRequest", message = "Aucun enregistrement reçu." });

        try
        {
            await using var stream = audio.OpenReadStream();
            var contentType = string.IsNullOrWhiteSpace(audio.ContentType) ? "audio/webm" : audio.ContentType;
            var text = await mediator.Send(
                new TranscribeSpeechCommand(stream, audio.Length, FileNameFor(contentType), contentType), cancellationToken);
            return new SpokenTextDto(text);
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { code = "InvalidRequest", message = ex.Message });
        }
        catch (AiServiceException ex)
        {
            return AiError(ex);
        }
    }

    /// <summary>The provider recognises the format by the file's extension.</summary>
    private static string FileNameFor(string contentType)
    {
        var type = contentType.Split(';')[0].Trim().ToLowerInvariant();
        return type switch
        {
            "audio/mp4" or "audio/m4a" or "audio/x-m4a" => "parole.m4a",
            "audio/mpeg" or "audio/mp3" => "parole.mp3",
            "audio/ogg" => "parole.ogg",
            "audio/wav" or "audio/x-wav" or "audio/wave" => "parole.wav",
            _ => "parole.webm",
        };
    }

    private ObjectResult AiError(AiServiceException ex) => StatusCode(
        ex.Kind switch
        {
            AiErrorKind.Timeout => StatusCodes.Status504GatewayTimeout,
            AiErrorKind.InvalidResponse => StatusCodes.Status502BadGateway,
            AiErrorKind.Refused => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status503ServiceUnavailable,
        },
        new { code = ex.Kind.ToString(), message = ex.StudentMessage });
}

public sealed record SpeechRequest(string? Text);

public sealed record VoiceStatusDto(bool Available);

public sealed record SpokenTextDto(string Text);
