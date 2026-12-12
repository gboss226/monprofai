using System.Globalization;
using System.Text.Json;

namespace MonProfAI.Application.UseCases.Board;

/// <summary>
/// Sums up the board actions of a saved message in one line of text, so that the tutor remembers what it drew
/// when the conversation goes on. Deterministic: the same actions always give the same text, which keeps the
/// replayed history identical from one question to the next.
/// </summary>
public static class BoardSummary
{
    public static string? Describe(string? boardJson)
    {
        if (string.IsNullOrWhiteSpace(boardJson))
            return null;

        List<string> parts;
        try
        {
            using var doc = JsonDocument.Parse(boardJson);
            parts = doc.RootElement.EnumerateArray().Select(DescribeAction).Where(p => p is not null).Select(p => p!).ToList();
        }
        catch (JsonException)
        {
            return null;
        }

        return parts.Count == 0 ? null : $"[Au tableau : {string.Join(" ; ", parts)}]";
    }

    private static string? DescribeAction(JsonElement a)
    {
        string S(string key) => a.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        string N(string key) => a.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble().ToString("0.##", CultureInfo.InvariantCulture)
            : "?";
        string Named(string label) => S("nom").Length > 0 ? $"{label} {S("nom")}" : label;

        return S("type") switch
        {
            "formule" => $"formule ${S("latex")}$",
            "repere" => $"repère {S("repere")}",
            "point" => $"point {S("nom")}({N("x")} ; {N("y")})",
            "segment" => $"{Named("segment")} de ({N("x1")} ; {N("y1")}) à ({N("x2")} ; {N("y2")})",
            "vecteur" => $"{Named("vecteur")} de ({N("x1")} ; {N("y1")}) à ({N("x2")} ; {N("y2")})",
            "droite" => $"{Named("droite")} par ({N("x1")} ; {N("y1")}) et ({N("x2")} ; {N("y2")})",
            "cercle" => $"{Named("cercle")} de centre ({N("cx")} ; {N("cy")}) et de rayon {N("r")}",
            "angle" => $"{Named("angle")} de sommet ({N("sx")} ; {N("sy")})",
            "fonction" => $"courbe de {S("expression")}",
            "entourer" => "zone entourée sur la feuille de l'élève",
            "effacer" => $"effacé : {S("cible")}",
            _ => null,
        };
    }
}
