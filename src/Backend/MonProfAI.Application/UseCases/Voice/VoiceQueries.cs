using FluentValidation;
using MediatR;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Application.UseCases.Voice;

/// <summary>Which speech services are configured; for the others, the page uses the browser's.</summary>
public sealed record GetVoiceStatusQuery : IRequest<VoiceStatus>;

/// <param name="Speech">The server can give the tutor's voice.</param>
/// <param name="Transcription">The server can write down what the student says.</param>
public sealed record VoiceStatus(bool Speech, bool Transcription);

public sealed class GetVoiceStatusQueryHandler(IVoiceService voice) : IRequestHandler<GetVoiceStatusQuery, VoiceStatus>
{
    public Task<VoiceStatus> Handle(GetVoiceStatusQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new VoiceStatus(voice.CanSpeak, voice.CanTranscribe));
}

/// <summary>One sentence of the tutor, said aloud (MP3). Nothing is stored.</summary>
public sealed record SpeakTextQuery(string Text) : IRequest<Stream>
{
    /// <summary>The page sends one sentence at a time; this leaves room for a long one.</summary>
    public const int MaxLength = 1000;
}

public sealed class SpeakTextQueryValidator : AbstractValidator<SpeakTextQuery>
{
    public SpeakTextQueryValidator()
    {
        RuleFor(q => q.Text).NotEmpty().MaximumLength(SpeakTextQuery.MaxLength);
    }
}

public sealed class SpeakTextQueryHandler(IVoiceService voice) : IRequestHandler<SpeakTextQuery, Stream>
{
    public Task<Stream> Handle(SpeakTextQuery request, CancellationToken cancellationToken) =>
        voice.SpeakAsync(request.Text.Trim(), cancellationToken);
}

/// <summary>What the student said at the microphone, written down. The audio is not stored.</summary>
public sealed record TranscribeSpeechCommand(Stream Audio, long Length, string FileName, string ContentType) : IRequest<string>
{
    /// <summary>About two minutes of speech in a compressed format: far more than one answer.</summary>
    public const long MaxBytes = 10 * 1024 * 1024;
}

public sealed class TranscribeSpeechCommandValidator : AbstractValidator<TranscribeSpeechCommand>
{
    public TranscribeSpeechCommandValidator()
    {
        RuleFor(c => c.Length).GreaterThan(0).LessThanOrEqualTo(TranscribeSpeechCommand.MaxBytes);
        RuleFor(c => c.ContentType).Must(t => t.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
                                              || t.StartsWith("video/webm", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Envoie un enregistrement audio.");
    }
}

public sealed class TranscribeSpeechCommandHandler(IVoiceService voice) : IRequestHandler<TranscribeSpeechCommand, string>
{
    public Task<string> Handle(TranscribeSpeechCommand request, CancellationToken cancellationToken) =>
        voice.TranscribeAsync(request.Audio, request.FileName, request.ContentType, cancellationToken);
}
