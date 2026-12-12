using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Application.UseCases.Board;

/// <summary>
/// The shared whiteboard tools. The model calls them while it explains; the server checks each call and turns it
/// into a board action (a small JSON object with a "type") that the page draws. Nothing is drawn from an unchecked
/// call: a bad input is refused with a message the model can read and fix.
/// </summary>
public static class BoardTools
{
    public const double MaxCoordinate = 1000;
    public const int MaxLatexLength = 300;
    public const int MaxNameLength = 12;
    public const int MaxExpressionLength = 120;
    public const int MaxCommentLength = 200;

    public static readonly IReadOnlyList<string> FrameTypes = new[] { "orthonorme", "plan_complexe", "droite_graduee", "cercle_trigo" };
    public static readonly IReadOnlyList<string> EraseTargets = new[] { "tout", "figure", "formules", "annotations" };

    // Only what a school function needs: no letters other than x and known function names (checked below).
    private static readonly Regex ExpressionChars = new(@"^[0-9x+\-*/^().,\s a-z]*$", RegexOptions.Compiled);
    private static readonly HashSet<string> AllowedFunctions =
        new() { "x", "sin", "cos", "tan", "sqrt", "exp", "ln", "log", "abs", "pi", "e" };

    public static readonly IReadOnlyList<AiTool> Definitions = new[]
    {
        Tool("ecrire_formule",
            "Écrit une formule ou une ligne de calcul au tableau, sous les précédentes. À utiliser pour chaque formule clé dont tu parles.",
            """{"type":"object","properties":{"latex":{"type":"string","description":"La formule en LaTeX, sans $."},"legende":{"type":"string","description":"Courte légende facultative, en français."}},"required":["latex"]}"""),
        Tool("dessiner_repere",
            "Efface la figure et trace un nouveau repère. orthonorme : repère classique ; plan_complexe : axes Re et Im ; droite_graduee : une seule droite horizontale ; cercle_trigo : repère avec le cercle unité.",
            """{"type":"object","properties":{"type":{"type":"string","enum":["orthonorme","plan_complexe","droite_graduee","cercle_trigo"]},"xmin":{"type":"number"},"xmax":{"type":"number"},"ymin":{"type":"number"},"ymax":{"type":"number"}},"required":["type"]}"""),
        Tool("dessiner_point",
            "Place un point nommé dans le repère.",
            """{"type":"object","properties":{"nom":{"type":"string"},"x":{"type":"number"},"y":{"type":"number"}},"required":["nom","x","y"]}"""),
        Tool("dessiner_segment",
            "Trace un segment entre deux points du repère.",
            """{"type":"object","properties":{"x1":{"type":"number"},"y1":{"type":"number"},"x2":{"type":"number"},"y2":{"type":"number"},"nom":{"type":"string"}},"required":["x1","y1","x2","y2"]}"""),
        Tool("dessiner_vecteur",
            "Trace un vecteur (une flèche) d'un point de départ à un point d'arrivée.",
            """{"type":"object","properties":{"x1":{"type":"number"},"y1":{"type":"number"},"x2":{"type":"number"},"y2":{"type":"number"},"nom":{"type":"string"}},"required":["x1","y1","x2","y2"]}"""),
        Tool("dessiner_droite",
            "Trace la droite qui passe par deux points.",
            """{"type":"object","properties":{"x1":{"type":"number"},"y1":{"type":"number"},"x2":{"type":"number"},"y2":{"type":"number"},"nom":{"type":"string"}},"required":["x1","y1","x2","y2"]}"""),
        Tool("dessiner_cercle",
            "Trace un cercle de centre (cx, cy) et de rayon r.",
            """{"type":"object","properties":{"cx":{"type":"number"},"cy":{"type":"number"},"r":{"type":"number"},"nom":{"type":"string"}},"required":["cx","cy","r"]}"""),
        Tool("dessiner_angle",
            "Marque l'angle de sommet (sx, sy) entre la demi-droite vers (x1, y1) et celle vers (x2, y2), dans le sens direct. droit = true pour un angle droit.",
            """{"type":"object","properties":{"sx":{"type":"number"},"sy":{"type":"number"},"x1":{"type":"number"},"y1":{"type":"number"},"x2":{"type":"number"},"y2":{"type":"number"},"nom":{"type":"string","description":"Par exemple θ ou α."},"droit":{"type":"boolean"}},"required":["sx","sy","x1","y1","x2","y2"]}"""),
        Tool("dessiner_fonction",
            "Trace la courbe d'une fonction de x sur [xmin, xmax]. Expression avec x, + - * / ^, parenthèses et sin, cos, tan, sqrt, exp, ln, abs, pi.",
            """{"type":"object","properties":{"expression":{"type":"string","description":"Par exemple 2*x^2 - 3*x + 1"},"xmin":{"type":"number"},"xmax":{"type":"number"},"nom":{"type":"string"}},"required":["expression"]}"""),
        Tool("entourer",
            "Entoure en rouge une erreur sur la feuille de l'élève (coordonnées entre 0 et 1, depuis le coin en haut à gauche de la capture) et écrit un mot à côté, comme un prof au stylo rouge.",
            """{"type":"object","properties":{"x":{"type":"number"},"y":{"type":"number"},"largeur":{"type":"number"},"hauteur":{"type":"number"},"commentaire":{"type":"string","description":"Le mot écrit à côté, court (40 caractères au plus), qui désigne l'erreur sans la corriger : « oublie pas le −1 »."}},"required":["x","y","largeur","hauteur"]}"""),
        Tool("effacer",
            "Efface une partie du tableau : tout, la figure, les formules ou les annotations sur la feuille de l'élève.",
            """{"type":"object","properties":{"cible":{"type":"string","enum":["tout","figure","formules","annotations"]}},"required":["cible"]}"""),
    };

    public static readonly IReadOnlySet<string> Names = Definitions.Select(d => d.Name).ToHashSet();

    public static bool IsBoardTool(string name) => Names.Contains(name);

    /// <summary>
    /// Checks a call and turns it into a board action. On a bad input, the outcome is an error the model can read
    /// and nothing is drawn.
    /// </summary>
    public static AiToolOutcome Execute(string name, JsonElement input)
    {
        try
        {
            var action = name switch
            {
                "ecrire_formule" => Obj("formule", ("latex", Text(input, "latex", MaxLatexLength)),
                    ("legende", OptionalText(input, "legende", MaxCommentLength))),
                "dessiner_repere" => Frame(input),
                "dessiner_point" => Obj("point", ("nom", Text(input, "nom", MaxNameLength)),
                    ("x", Num(input, "x")), ("y", Num(input, "y"))),
                "dessiner_segment" or "dessiner_vecteur" or "dessiner_droite" => TwoPoints(name, input),
                "dessiner_cercle" => Circle(input),
                "dessiner_angle" => Angle(input),
                "dessiner_fonction" => Function(input),
                "entourer" => Circling(input),
                "effacer" => Obj("effacer", ("cible", OneOf(input, "cible", EraseTargets))),
                _ => throw new BoardInputException($"Outil inconnu : {name}."),
            };
            return new AiToolOutcome("Fait.", Payload: action);
        }
        catch (BoardInputException ex)
        {
            return new AiToolOutcome($"Rien n'a été dessiné : {ex.Message} Corrige l'appel si besoin.", IsError: true);
        }
    }

    private static JsonObject Frame(JsonElement input)
    {
        var type = OneOf(input, "type", FrameTypes);
        var (dxmin, dxmax, dymin, dymax) = type switch
        {
            "cercle_trigo" => (-1.5, 1.5, -1.5, 1.5),
            "droite_graduee" => (-5.0, 5.0, -1.0, 1.0),
            _ => (-5.0, 5.0, -5.0, 5.0),
        };
        var xmin = OptionalNum(input, "xmin") ?? dxmin;
        var xmax = OptionalNum(input, "xmax") ?? dxmax;
        var ymin = OptionalNum(input, "ymin") ?? dymin;
        var ymax = OptionalNum(input, "ymax") ?? dymax;
        if (xmin >= xmax || ymin >= ymax)
            throw new BoardInputException("il faut xmin < xmax et ymin < ymax.");
        return Obj("repere", ("repere", type), ("xmin", xmin), ("xmax", xmax), ("ymin", ymin), ("ymax", ymax));
    }

    private static JsonObject TwoPoints(string name, JsonElement input)
    {
        var x1 = Num(input, "x1");
        var y1 = Num(input, "y1");
        var x2 = Num(input, "x2");
        var y2 = Num(input, "y2");
        if (x1 == x2 && y1 == y2)
            throw new BoardInputException("les deux points sont confondus.");
        var type = name switch { "dessiner_vecteur" => "vecteur", "dessiner_droite" => "droite", _ => "segment" };
        return Obj(type, ("x1", x1), ("y1", y1), ("x2", x2), ("y2", y2), ("nom", OptionalText(input, "nom", MaxNameLength)));
    }

    private static JsonObject Circle(JsonElement input)
    {
        var r = Num(input, "r");
        if (r <= 0)
            throw new BoardInputException("le rayon doit être positif.");
        return Obj("cercle", ("cx", Num(input, "cx")), ("cy", Num(input, "cy")), ("r", r),
            ("nom", OptionalText(input, "nom", MaxNameLength)));
    }

    private static JsonObject Angle(JsonElement input)
    {
        var sx = Num(input, "sx");
        var sy = Num(input, "sy");
        var x1 = Num(input, "x1");
        var y1 = Num(input, "y1");
        var x2 = Num(input, "x2");
        var y2 = Num(input, "y2");
        if ((x1 == sx && y1 == sy) || (x2 == sx && y2 == sy))
            throw new BoardInputException("un côté de l'angle part du sommet lui-même.");
        var right = input.TryGetProperty("droit", out var d) && d.ValueKind == JsonValueKind.True;
        return Obj("angle", ("sx", sx), ("sy", sy), ("x1", x1), ("y1", y1), ("x2", x2), ("y2", y2),
            ("nom", OptionalText(input, "nom", MaxNameLength)), ("droit", right));
    }

    private static JsonObject Function(JsonElement input)
    {
        var expression = Text(input, "expression", MaxExpressionLength).ToLowerInvariant();
        if (!ExpressionChars.IsMatch(expression))
            throw new BoardInputException("l'expression contient des caractères non autorisés.");
        foreach (Match word in Regex.Matches(expression, "[a-z]+"))
        {
            if (!AllowedFunctions.Contains(word.Value))
                throw new BoardInputException($"« {word.Value} » n'est pas une fonction autorisée.");
        }
        var xmin = OptionalNum(input, "xmin") ?? -5;
        var xmax = OptionalNum(input, "xmax") ?? 5;
        if (xmin >= xmax)
            throw new BoardInputException("il faut xmin < xmax.");
        return Obj("fonction", ("expression", expression), ("xmin", xmin), ("xmax", xmax),
            ("nom", OptionalText(input, "nom", MaxNameLength)));
    }

    private static JsonObject Circling(JsonElement input)
    {
        double Unit(string key)
        {
            var v = Num(input, key);
            return v is >= 0 and <= 1 ? v : throw new BoardInputException($"« {key} » doit être entre 0 et 1.");
        }
        var x = Unit("x");
        var y = Unit("y");
        var w = Unit("largeur");
        var h = Unit("hauteur");
        if (w == 0 || h == 0 || x + w > 1.0001 || y + h > 1.0001)
            throw new BoardInputException("la zone doit rester dans la feuille et ne pas être vide.");
        return Obj("entourer", ("x", x), ("y", y), ("largeur", w), ("hauteur", h),
            ("commentaire", OptionalText(input, "commentaire", MaxCommentLength)));
    }

    private static JsonObject Obj(string type, params (string Key, object? Value)[] fields)
    {
        var obj = new JsonObject { ["type"] = type };
        foreach (var (key, value) in fields)
        {
            if (value is not null)
                obj[key] = JsonValue.Create(value);
        }
        return obj;
    }

    private static double Num(JsonElement input, string key) =>
        OptionalNum(input, key) ?? throw new BoardInputException($"« {key} » manque.");

    private static double? OptionalNum(JsonElement input, string key)
    {
        if (!input.TryGetProperty(key, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var number) || !double.IsFinite(number))
            throw new BoardInputException($"« {key} » doit être un nombre.");
        if (Math.Abs(number) > MaxCoordinate)
            throw new BoardInputException($"« {key} » est trop grand (au plus {MaxCoordinate}).");
        return number;
    }

    private static string Text(JsonElement input, string key, int maxLength) =>
        OptionalText(input, key, maxLength) ?? throw new BoardInputException($"« {key} » manque.");

    private static string? OptionalText(JsonElement input, string key, int maxLength)
    {
        if (!input.TryGetProperty(key, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new BoardInputException($"« {key} » doit être un texte.");
        var text = value.GetString()!.Trim();
        if (text.Length == 0)
            return null;
        return text.Length <= maxLength ? text : throw new BoardInputException($"« {key} » est trop long (au plus {maxLength} caractères).");
    }

    private static string OneOf(JsonElement input, string key, IReadOnlyList<string> allowed)
    {
        var value = Text(input, key, 40);
        return allowed.Contains(value)
            ? value
            : throw new BoardInputException($"« {key} » doit valoir {string.Join(", ", allowed)}.");
    }

    private static AiTool Tool(string name, string description, string schema)
    {
        using var doc = JsonDocument.Parse(schema);
        return new AiTool(name, description, doc.RootElement.Clone());
    }

    private sealed class BoardInputException : Exception
    {
        public BoardInputException(string message) : base(message) { }
    }
}
