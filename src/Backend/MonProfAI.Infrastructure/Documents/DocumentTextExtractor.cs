using System.IO.Compression;
using System.Text;
using System.Xml;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CourseDocuments;
using UglyToad.PdfPig;

namespace MonProfAI.Infrastructure.Documents;

/// <summary>Text of a PDF (its text layer, with PdfPig), a Word .docx (its XML) or a text file. Nothing is run or stored.</summary>
public sealed class DocumentTextExtractor : IDocumentTextExtractor
{
    public const int MaxPdfPages = 60;

    public ExtractedText Extract(string kind, byte[] content)
    {
        try
        {
            return kind switch
            {
                "pdf" => Pdf(content),
                "docx" => new ExtractedText(Docx(content), null),
                "texte" => new ExtractedText(Encoding.UTF8.GetString(content), null),
                _ => throw new CourseDocumentException("Ce type de fichier n'est pas accepté."),
            };
        }
        catch (CourseDocumentException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new CourseDocumentException("Ce fichier est illisible ou protégé. Enregistre-le à nouveau, ou prends les pages en photo.");
        }
    }

    private static ExtractedText Pdf(byte[] content)
    {
        using var pdf = PdfDocument.Open(content);
        if (pdf.NumberOfPages > MaxPdfPages)
            throw new CourseDocumentException($"Ce PDF a {pdf.NumberOfPages} pages : envoie seulement le chapitre ({MaxPdfPages} pages au plus).");
        var sb = new StringBuilder();
        foreach (var page in pdf.GetPages())
        {
            // Words in reading order, a line break where the baseline changes.
            double? lastY = null;
            foreach (var word in page.GetWords())
            {
                var y = Math.Round(word.BoundingBox.Bottom);
                if (lastY is { } previous && Math.Abs(previous - y) > 2)
                    sb.Append('\n');
                else if (lastY is not null)
                    sb.Append(' ');
                sb.Append(word.Text);
                lastY = y;
            }
            sb.Append("\n\n");
        }
        return new ExtractedText(sb.ToString(), pdf.NumberOfPages);
    }

    /// <summary>The paragraphs of word/document.xml (w:p), their runs' text (w:t), tabs and breaks.</summary>
    private static string Docx(byte[] content)
    {
        using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
        var entry = zip.GetEntry("word/document.xml") ?? throw new CourseDocumentException("Ce fichier Word est illisible.");
        if (entry.Length > 50 * 1024 * 1024)
            throw new CourseDocumentException("Ce fichier Word est trop gros.");
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var sb = new StringBuilder();
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element)
            {
                switch (reader.LocalName)
                {
                    case "t":
                        sb.Append(reader.ReadElementContentAsString());
                        break;
                    case "tab":
                        sb.Append('\t');
                        break;
                    case "br":
                        sb.Append('\n');
                        break;
                }
            }
            else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "p")
                sb.Append('\n');
        }
        return sb.ToString();
    }
}
