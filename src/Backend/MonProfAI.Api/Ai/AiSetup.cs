using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Admin;
using MonProfAI.Infrastructure.Ai;

namespace MonProfAI.Api.Ai;

/// <summary>Registers the AI tutor: provider adapter, API key and per-student rate limit.</summary>
public static class AiSetup
{
    public const string RateLimitPolicy = "ai-per-user";
    public const string VoiceRateLimitPolicy = "voice-per-user";

    public static IServiceCollection AddAiTutor(
        this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        var options = configuration.GetSection(AiOptions.SectionName).Get<AiOptions>() ?? new AiOptions();
        services.AddSingleton(options);

        // What each call uses and costs, for the administrator's statistics.
        var prices = configuration.GetSection(AiPrices.SectionName).Get<Dictionary<string, ModelPrice>>();
        services.AddSingleton(new AiPrices(prices));
        services.AddHttpContextAccessor();
        services.AddSingleton<IAiUsageRecorder, AiUsageRecorder>();

        // Keys stay on the server: environment variable first, then the git-ignored .env file.
        string? Read(string variable) => configuration[variable] ?? DotEnvFile.ReadValue(contentRootPath, variable);

        options.Provider = Read(AiOptions.ProviderVariable) ?? options.Provider;
        var provider = options.Provider.Trim().ToLowerInvariant();

        switch (provider)
        {
            case "anthropic":
            {
                var apiKey = Read(AiOptions.ApiKeyVariable);
                services.AddSingleton<IAiChatService>(sp => new AnthropicChatService(
                    apiKey, options, sp.GetRequiredService<ILogger<AnthropicChatService>>(),
                    usage: sp.GetRequiredService<IAiUsageRecorder>()));
                break;
            }
            case "openai":
            {
                var apiKey = Read(AiOptions.OpenAiKeyVariable);
                services.AddSingleton<IAiChatService>(sp => new OpenAiChatService(
                    apiKey, options, sp.GetRequiredService<ILogger<OpenAiChatService>>(),
                    usage: sp.GetRequiredService<IAiUsageRecorder>()));
                break;
            }
            default:
                throw new InvalidOperationException(
                    $"Unknown AI provider '{options.Provider}': set {AiOptions.ProviderVariable} to anthropic or openai");
        }

        // The voice does not depend on the tutor's model: ElevenLabs speaks when its key is set (OpenAI otherwise),
        // OpenAI writes down what the student says. Without keys, the page uses the browser's voice.
        var openAiKey = Read(AiOptions.OpenAiKeyVariable);
        var elevenLabsKey = Read(AiOptions.ElevenLabsKeyVariable);
        services.AddSingleton<IVoiceService>(sp =>
        {
            var usage = sp.GetRequiredService<IAiUsageRecorder>();
            IVoiceService openAi = string.IsNullOrWhiteSpace(openAiKey)
                ? new UnavailableVoiceService()
                : new OpenAiVoiceService(openAiKey, options, sp.GetRequiredService<ILogger<OpenAiVoiceService>>());
            IVoiceService speech = string.IsNullOrWhiteSpace(elevenLabsKey)
                ? new MeteredVoiceService(openAi, usage, "openai", options.OpenAi.SpeechModel)
                : new MeteredVoiceService(
                    new ElevenLabsVoiceService(elevenLabsKey, options, sp.GetRequiredService<ILogger<ElevenLabsVoiceService>>()),
                    usage, "elevenlabs", options.ElevenLabs.Model);
            return new CombinedVoiceService(speech, new MeteredVoiceService(openAi, usage, "openai", options.OpenAi.TranscriptionModel));
        });

        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(RateLimitPolicy, httpContext =>
            {
                // Routes using this policy require authentication, so the user id is always there.
                var partitionKey = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                                   ?? httpContext.Connection.RemoteIpAddress?.ToString()
                                   ?? "anonymous";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.RateLimit.PermitLimit,
                    Window = TimeSpan.FromMinutes(options.RateLimit.WindowMinutes),
                    QueueLimit = 0,
                });
            });

            // The voice is called once per sentence: a separate, larger budget.
            limiter.AddPolicy(VoiceRateLimitPolicy, httpContext =>
            {
                var partitionKey = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                                   ?? httpContext.Connection.RemoteIpAddress?.ToString()
                                   ?? "anonymous";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.RateLimit.VoicePermitLimit,
                    Window = TimeSpan.FromMinutes(options.RateLimit.WindowMinutes),
                    QueueLimit = 0,
                });
            });

            limiter.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                var minutes = options.RateLimit.WindowMinutes;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                    minutes = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalMinutes));
                }

                await response.WriteAsJsonAsync(new
                {
                    code = "RateLimited",
                    message = $"Tu as posé beaucoup de questions ! Tu pourras en poser de nouvelles dans {minutes} minute(s).",
                }, cancellationToken);
            };
        });

        return services;
    }
}
