namespace MonProfAI.Infrastructure.Ai;

/// <summary>
/// Settings of the "Ai" configuration section. API keys are not here: they come from the environment or the
/// git-ignored .env file (AI_API_KEY for Anthropic, OPENAI_API_KEY for OpenAI).
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>Environment variable (or .env entry) that holds the Anthropic API key.</summary>
    public const string ApiKeyVariable = "AI_API_KEY";

    /// <summary>Environment variable (or .env entry) that holds the OpenAI API key.</summary>
    public const string OpenAiKeyVariable = "OPENAI_API_KEY";

    /// <summary>Environment variable (or .env entry) that holds the ElevenLabs API key: when set, it gives the tutor's voice.</summary>
    public const string ElevenLabsKeyVariable = "ELEVENLABS_API_KEY";

    /// <summary>Environment variable (or .env entry) that overrides <see cref="Provider"/>: "anthropic" or "openai".</summary>
    public const string ProviderVariable = "AI_PROVIDER";

    /// <summary>Provider adapter to use: "Anthropic" or "OpenAI" (case ignored).</summary>
    public string Provider { get; set; } = "Anthropic";

    /// <summary>Claude model, when the provider is Anthropic.</summary>
    public string Model { get; set; } = "claude-opus-5-5";

    public OpenAiOptions OpenAi { get; set; } = new();

    public ElevenLabsOptions ElevenLabs { get; set; } = new();

    public sealed class ElevenLabsOptions
    {
        public string BaseUrl { get; set; } = "https://api.elevenlabs.io/v1/";

        /// <summary>"Paul K — French E-Learning &amp; Training": a native French voice, warm and teacher-like.</summary>
        public string VoiceId { get; set; } = "0igQGE0lbNpTaWsexf1r";

        /// <summary>Fastest of the models tried, and the one that best says the maths ("d'affixe −1 + 2i").</summary>
        public string Model { get; set; } = "eleven_v4_turbo";

        public string OutputFormat { get; set; } = "mp3_44100_128";
    }

    public sealed class OpenAiOptions
    {
        public string BaseUrl { get; set; } = "https://api.openai.com/v1/";

        /// <summary>Chat model of the tutor.</summary>
        public string Model { get; set; } = "gpt-5.5";

        /// <summary>"minimal", "low", "medium" or "high" for reasoning models; empty for models without reasoning.</summary>
        public string? ReasoningEffort { get; set; } = "low";

        /// <summary>Voice of the tutor (text to speech).</summary>
        public string SpeechModel { get; set; } = "gpt-4o-mini-tts";

        public string Voice { get; set; } = "coral";

        /// <summary>How the voice should sound (models that take instructions).</summary>
        public string VoiceInstructions { get; set; } =
            "Tu es un professeur de mathématiques français, chaleureux et patient. Parle en français de France, " +
            "d'un ton naturel et encourageant, à un rythme posé, comme en cours particulier.";

        /// <summary>Speech to text, for what the student says.</summary>
        public string TranscriptionModel { get; set; } = "gpt-4o-transcribe";
    }

    /// <summary>Hard cap on the length of one answer, which also caps its cost.</summary>
    public int MaxTokens { get; set; } = 8000;

    /// <summary>Time allowed for one call to the provider, retries included.</summary>
    public int TimeoutSeconds { get; set; } = 60;

    public RateLimitOptions RateLimit { get; set; } = new();

    public sealed class RateLimitOptions
    {
        /// <summary>Questions one student may ask per window.</summary>
        public int PermitLimit { get; set; } = 30;

        public int WindowMinutes { get; set; } = 60;

        /// <summary>Voice calls (one per spoken sentence, one per spoken answer) one student may make per window.</summary>
        public int VoicePermitLimit { get; set; } = 1500;
    }
}
