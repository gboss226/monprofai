using System.Text.Json;
using System.Text.Json.Nodes;
using MonProfAI.Application.UseCases.Board;
using Xunit;

namespace MonProfAI.Tests.UseCases.Board;

public class BoardToolsTests
{
    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static JsonObject Drawn(string tool, string json)
    {
        var outcome = BoardTools.Execute(tool, Input(json));
        Assert.False(outcome.IsError, outcome.Content);
        return Assert.IsType<JsonObject>(outcome.Payload);
    }

    private static string Refused(string tool, string json)
    {
        var outcome = BoardTools.Execute(tool, Input(json));
        Assert.True(outcome.IsError);
        Assert.Null(outcome.Payload);
        return outcome.Content;
    }

    [Fact]
    public void EveryToolHasAnObjectSchema()
    {
        Assert.Equal(11, BoardTools.Definitions.Count);
        Assert.All(BoardTools.Definitions, t => Assert.Equal("object", t.InputSchema.GetProperty("type").GetString()));
    }

    [Fact]
    public void ValidCalls_BecomeBoardActions()
    {
        Assert.Equal("formule", Drawn("ecrire_formule", """{"latex":"z = r e^{i\\theta}"}""")["type"]!.GetValue<string>());

        var frame = Drawn("dessiner_repere", """{"type":"plan_complexe"}""");
        Assert.Equal("plan_complexe", frame["repere"]!.GetValue<string>());
        Assert.Equal(-5, frame["xmin"]!.GetValue<double>());

        var point = Drawn("dessiner_point", """{"nom":"M","x":2,"y":1}""");
        Assert.Equal(("M", 2.0, 1.0), (point["nom"]!.GetValue<string>(), point["x"]!.GetValue<double>(), point["y"]!.GetValue<double>()));

        Assert.Equal("vecteur", Drawn("dessiner_vecteur", """{"x1":0,"y1":0,"x2":2,"y2":1,"nom":"u"}""")["type"]!.GetValue<string>());
        Assert.Equal("angle", Drawn("dessiner_angle", """{"sx":0,"sy":0,"x1":1,"y1":0,"x2":2,"y2":1,"nom":"θ"}""")["type"]!.GetValue<string>());
        Assert.Equal("sqrt(x) + 2*x^2", Drawn("dessiner_fonction", """{"expression":"sqrt(x) + 2*x^2"}""")["expression"]!.GetValue<string>());
        Assert.Equal("entourer", Drawn("entourer", """{"x":0.1,"y":0.4,"largeur":0.5,"hauteur":0.1}""")["type"]!.GetValue<string>());
        Assert.Equal("tout", Drawn("effacer", """{"cible":"tout"}""")["cible"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("dessiner_point", """{"nom":"A","x":"deux","y":1}""", "doit être un nombre")]
    [InlineData("dessiner_point", """{"nom":"A","y":1}""", "« x » manque")]
    [InlineData("dessiner_point", """{"nom":"A","x":5000,"y":1}""", "trop grand")]
    [InlineData("dessiner_repere", """{"type":"spirale"}""", "doit valoir")]
    [InlineData("dessiner_repere", """{"type":"orthonorme","xmin":3,"xmax":1}""", "xmin < xmax")]
    [InlineData("dessiner_cercle", """{"cx":0,"cy":0,"r":-1}""", "rayon")]
    [InlineData("dessiner_segment", """{"x1":1,"y1":1,"x2":1,"y2":1}""", "confondus")]
    [InlineData("dessiner_fonction", """{"expression":"alert(1)"}""", "n'est pas une fonction autorisée")]
    [InlineData("dessiner_fonction", """{"expression":"x; fetch('/')"}""", "caractères non autorisés")]
    [InlineData("entourer", """{"x":0.8,"y":0.1,"largeur":0.5,"hauteur":0.1}""", "rester dans la feuille")]
    [InlineData("ecrire_formule", """{"legende":"sans formule"}""", "« latex » manque")]
    [InlineData("lancer_fusee", """{}""", "Outil inconnu")]
    public void InvalidCalls_AreRefusedWithAReadableReason(string tool, string json, string expected)
    {
        Assert.Contains(expected, Refused(tool, json));
    }

    [Fact]
    public void TooLongLatex_IsRefused()
    {
        Refused("ecrire_formule", JsonSerializer.Serialize(new { latex = new string('x', BoardTools.MaxLatexLength + 1) }));
    }

    [Fact]
    public void BoardSummary_DescribesTheDrawingDeterministically()
    {
        var board = new JsonArray
        {
            Drawn("dessiner_repere", """{"type":"plan_complexe"}"""),
            Drawn("dessiner_point", """{"nom":"M","x":2,"y":1.5}"""),
            Drawn("ecrire_formule", """{"latex":"z = 2 + 1{,}5i"}"""),
        }.ToJsonString();

        var summary = BoardSummary.Describe(board);

        Assert.Equal("[Au tableau : repère plan_complexe ; point M(2 ; 1.5) ; formule $z = 2 + 1{,}5i$]", summary);
        Assert.Equal(summary, BoardSummary.Describe(board));
        Assert.Null(BoardSummary.Describe(null));
        Assert.Null(BoardSummary.Describe("pas du json"));
    }
}
