namespace MonProfAI.Application.Interfaces;

/// <summary>The text of an uploaded file: a PDF with a text layer, a Word file (.docx) or a text file.</summary>
public interface IDocumentTextExtractor
{
    /// <param name="kind">pdf, docx or texte (see <c>CourseDocumentRules.KindOf</c>).</param>
    /// <exception cref="UseCases.CourseDocuments.CourseDocumentException">The file cannot be read.</exception>
    ExtractedText Extract(string kind, byte[] content);
}

/// <param name="Pages">Pages of a PDF; null otherwise.</param>
public sealed record ExtractedText(string Text, int? Pages);
