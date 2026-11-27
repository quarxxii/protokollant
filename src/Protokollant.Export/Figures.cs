using System.Text;
using Protokollant.Core.Model;

namespace Protokollant.Export;

/// <summary>Eine nummerierte Abbildung des Protokolls (Nummerierung läuft über alle Punkte durch).</summary>
public sealed record Figure(int Number, Step Step, Capture Capture, string SourcePath, string ExportName)
{
    public bool Exists => File.Exists(SourcePath);
}

public static class Figures
{
    public static List<Figure> Build(ProtocolProject project, string projectFolder)
    {
        var list = new List<Figure>();
        var n = 0;
        for (var s = 0; s < project.Steps.Count; s++)
        {
            var step = project.Steps[s];
            foreach (var capture in step.Captures)
            {
                n++;
                var ext = Path.GetExtension(capture.File);
                if (string.IsNullOrEmpty(ext)) { ext = ".png"; }
                var stepPart = Slug(string.IsNullOrWhiteSpace(step.Number) ? (s + 1).ToString() : step.Number);
                var titlePart = Slug(step.Title);
                var name = $"{stepPart}_{(titlePart.Length > 0 ? titlePart + "_" : "")}Abb{n:00}{ext.ToLowerInvariant()}";
                var source = Path.GetFullPath(Path.Combine(projectFolder, capture.File));
                list.Add(new Figure(n, step, capture, source, name));
            }
        }

        return list;
    }

    /// <summary>Dateinamentauglich: Kleinbuchstaben, Umlaute aufgelöst, Rest zu „-“, höchstens 40 Zeichen.</summary>
    public static string Slug(string? text)
    {
        var sb = new StringBuilder();
        foreach (var ch in (text ?? "").ToLowerInvariant())
        {
            sb.Append(ch switch
            {
                'ä' => "ae", 'ö' => "oe", 'ü' => "ue", 'ß' => "ss",
                >= 'a' and <= 'z' or >= '0' and <= '9' => ch.ToString(),
                _ => "-",
            });
        }

        var slug = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "-{2,}", "-").Trim('-');
        return slug.Length > 40 ? slug[..40].Trim('-') : slug;
    }
}
