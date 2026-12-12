using System.Text;
using System.Text.Json;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Application.UseCases.Common;

/// <summary>Asks the model for a JSON answer and reads it, tolerating a Markdown code fence around it.</summary>
public static class AiJson
{
    /// <exception cref="AiServiceException">The provider failed, or the answer is not the JSON value asked for.</exception>
    public static async Task<JsonElement> AskAsync(
        IAiChatService ai, string systemPrompt, string message, JsonValueKind expected, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder();
        await foreach (var chunk in ai.StreamReplyAsync(
                           new AiChatRequest(systemPrompt, new[] { new AiChatMessage(AiChatRole.User, message) }),
                           cancellationToken))
            sb.Append(chunk);
        return Parse(sb.ToString(), expected) ?? throw new AiServiceException(AiErrorKind.InvalidResponse);
    }

    /// <summary>The first JSON array (or object) found in the text, or null.</summary>
    public static JsonElement? Parse(string text, JsonValueKind expected)
    {
        var (open, close) = expected == JsonValueKind.Array ? ('[', ']') : ('{', '}');
        var start = text.IndexOf(open);
        var end = text.LastIndexOf(close);
        if (start < 0 || end <= start)
            return null;
        try
        {
            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
            return doc.RootElement.ValueKind == expected ? doc.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? String(JsonElement element, string key, int max)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String)
            return null;
        var text = v.GetString()!.Trim();
        return text.Length == 0 ? null : text.Length <= max ? text : text[..max].TrimEnd() + "…";
    }
}
