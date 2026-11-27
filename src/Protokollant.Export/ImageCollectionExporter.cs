using System.Net;
using System.Text;
using Protokollant.Core.Model;

namespace Protokollant.Export;

/// <summary>
/// Schnell-Export „Bildersammlung“: eine einzelne HTML-Datei (Bilder eingebettet) mit allen Bildern,
/// Unterschriften und Notizen der Reihe nach. Lässt sich im Browser ansehen, drucken oder in Word kopieren.
/// </summary>
public static class ImageCollectionExporter
{
    public static void Export(ProtocolProject project, string projectFolder, string htmlPath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(htmlPath));
        if (!string.IsNullOrEmpty(directory)) { Directory.CreateDirectory(directory); }
        File.WriteAllText(htmlPath, BuildHtml(project, Figures.Build(project, projectFolder)), new UTF8Encoding(false));
    }

    public static string BuildHtml(ProtocolProject project, IReadOnlyList<Figure> figures)
    {
        static string H(string? s) => WebUtility.HtmlEncode(s ?? "");

        var html = new StringBuilder();
        html.AppendLine("<!doctype html><html lang=\"de\"><head><meta charset=\"utf-8\">");
        html.AppendLine($"<title>Bildersammlung – {H(project.Title)}</title>");
        html.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;max-width:900px;margin:2rem auto;padding:0 1rem}"
            + "figure{margin:1.5rem 0;break-inside:avoid}img{max-width:100%;border:1px solid #ccc}"
            + "figcaption{font-style:italic;margin-top:.3rem}pre{background:#f4f4f4;padding:.5rem;overflow:auto}</style></head><body>");
        html.AppendLine($"<h1>Bildersammlung: {H(project.Title)}</h1>");

        foreach (var step in project.Steps)
        {
            html.AppendLine($"<h2>{H(step.Number)}. {H(step.Title)}</h2>");
            foreach (var f in figures.Where(f => f.Step.Id == step.Id))
            {
                html.AppendLine("<figure>");
                html.AppendLine(f.Exists
                    ? $"<img alt=\"Abbildung {f.Number}\" src=\"data:{MimeType(f.SourcePath)};base64,{Convert.ToBase64String(File.ReadAllBytes(f.SourcePath))}\">"
                    : "<p><em>(Bilddatei fehlt)</em></p>");
                html.AppendLine($"<figcaption>Abbildung {f.Number}: {H(f.Capture.Caption)}</figcaption>");
                html.AppendLine("</figure>");
            }

            foreach (var note in step.Notes)
            {
                html.AppendLine($"<p><strong>{H(ClaudePackageExporter.KindName(note.Kind))}:</strong> {H(note.Text)}</p>");
            }
        }

        html.AppendLine("</body></html>");
        return html.ToString();
    }

    private static string MimeType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        _ => "image/png",
    };
}
