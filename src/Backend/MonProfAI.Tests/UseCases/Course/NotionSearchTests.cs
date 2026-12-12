using MonProfAI.Application.UseCases.Course;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.UseCases.Course;

public class NotionSearchTests
{
    private static readonly Chapter Derivation = new() { Title = "Dérivation", SchoolLevel = SchoolLevel.Premiere, Order = 3 };
    private static readonly Chapter Complexes = new() { Title = "Nombres complexes", SchoolLevel = SchoolLevel.Terminale, Order = 1 };
    private static readonly Chapter Triangles = new() { Title = "Triangles rectangles", SchoolLevel = SchoolLevel.Quatrieme, Order = 2 };

    private static Notion N(string title, Chapter chapter, int order = 0, string? description = null) =>
        new() { Id = Guid.NewGuid(), Title = title, Chapter = chapter, Order = order, ShortDescription = description };

    private static readonly Notion NombreDerive = N("Nombre dérivé", Derivation, 1);
    private static readonly Notion FonctionDerivee = N("Fonction dérivée et tableau de variations", Derivation, 2);
    private static readonly Notion FormeAlgebrique = N("Forme algébrique d'un nombre complexe", Complexes, 1);
    private static readonly Notion PlanComplexe = N("Représentation dans le plan complexe", Complexes, 2);
    private static readonly Notion Pythagore = N("Théorème de Pythagore", Triangles, 1, "Calculer une longueur dans un triangle rectangle.");

    private static readonly Notion[] All = [NombreDerive, FonctionDerivee, FormeAlgebrique, PlanComplexe, Pythagore];

    [Fact]
    public void FindsByTheStudentsWords_IgnoringAccentsAndEndings()
    {
        var found = NotionSearch.Find("je veux travailler les dérivées", All, SchoolLevel.Premiere);

        Assert.Equal([FonctionDerivee, NombreDerive], found.OrderBy(n => n.Title).ToArray());
        Assert.DoesNotContain(Pythagore, found);
    }

    [Fact]
    public void TitleMatchesComeFirst()
    {
        var found = NotionSearch.Find("les nombres complexes", All, SchoolLevel.Terminale);

        Assert.Equal(FormeAlgebrique, found[0]); // "nombre" and "complexe" are both in its title
        Assert.Contains(PlanComplexe, found);
    }

    [Fact]
    public void FindsAProperName()
    {
        Assert.Equal([Pythagore], NotionSearch.Find("pythagore", All, SchoolLevel.Terminale));
    }

    [Fact]
    public void OnlyCommonWords_FindNothing()
    {
        Assert.Empty(NotionSearch.Find("je veux faire des exercices", All, SchoolLevel.Terminale));
        Assert.Empty(NotionSearch.Find("", All, null));
    }
}
