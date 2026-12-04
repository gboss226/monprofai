namespace MonProfAI.Application.Interfaces;

/// <summary>
/// The tutor's voice and ears, provided by a speech service (one implementation per provider, in Infrastructure).
/// Nothing is recorded: audio only goes through to the provider and back. Failures are <see cref="AiServiceException"/>.
/// </summary>
public interface IVoiceService
{
    /// <summary>False when no speech service is configured: the page then uses the browser's own voice.</summary>
    bool IsAvailable { get; }

    /// <summary>Says <paramref name="text"/> in French. Returns MP3 audio, readable as it arrives.</summary>
    Task<Stream> SpeakAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>Writes down what the student said.</summary>
    /// <param name="fileName">Name with an extension matching the format (e.g. "parole.webm"), which the provider needs.</param>
    Task<string> TranscribeAsync(Stream audio, string fileName, string contentType, CancellationToken cancellationToken = default);
}
