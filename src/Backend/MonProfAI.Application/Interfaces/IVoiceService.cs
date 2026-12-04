namespace MonProfAI.Application.Interfaces;

/// <summary>
/// The tutor's voice and ears, provided by speech services (implementations per provider, in Infrastructure).
/// Nothing is recorded: audio only goes through to the provider and back. Failures are <see cref="AiServiceException"/>.
/// </summary>
public interface IVoiceService
{
    /// <summary>False when no voice service is configured: the page then uses the browser's own voice.</summary>
    bool CanSpeak { get; }

    /// <summary>False when no transcription service is configured: the page then uses the browser's recognition.</summary>
    bool CanTranscribe { get; }

    /// <summary>Says <paramref name="text"/> in French. Returns MP3 audio, readable as it arrives.</summary>
    Task<Stream> SpeakAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>Writes down what the student said.</summary>
    /// <param name="fileName">Name with an extension matching the format (e.g. "parole.webm"), which the provider needs.</param>
    Task<string> TranscribeAsync(Stream audio, string fileName, string contentType, CancellationToken cancellationToken = default);
}
