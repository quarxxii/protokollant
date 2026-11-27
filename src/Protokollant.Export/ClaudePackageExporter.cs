using System.IO.Compression;
using System.Text;
using Protokollant.Core.Model;

namespace Protokollant.Export;

/// <summary>
/// Paket für Claude (.zip): <c>bilder/</c> (sinnvoll benannt), <c>protokoll.md</c>
/// (Angabe, Gliederung, Unterschriften, Notizen, erkannter Text, Versionen) und <c>PROMPT.md</c>.
/// </summary>
public static class ClaudePackageExporter
{
    public static void Export(ProtocolProject project, string projectFolder, string zipPath)
    {
        var figures = Figures.Build(project, projectFolder);

        var directory = Path.GetDirectoryName(Path.GetFullPath(zipPath));
        if (!string.IsNullOrEmpty(directory)) { Directory.CreateDirectory(directory); }

        using var stream = new FileStream(zipPath, FileMode.Create, FileAccess.Write);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);

        foreach (var figure in figures.Where(f => f.Exists))
        {
            zip.CreateEntryFromFile(figure.SourcePath, $"bilder/{figure.ExportName}", CompressionLevel.NoCompression);
        }

        AddText(zip, "protokoll.md", BuildMarkdown(project, figures));
        AddText(zip, "PROMPT.md", Prompt);
    }

    public static string BuildMarkdown(ProtocolProject project, IReadOnlyList<Figure> figures)
    {
        var md = new StringBuilder();
        md.AppendLine($"# {Or(project.Title, "Laborprotokoll")}").AppendLine();

        md.AppendLine("## Deckblatt").AppendLine();
        foreach (var field in CoverFields.All.Concat(project.Cover.Keys).Distinct())
        {
            var value = project.CoverValue(field);
            if (!string.IsNullOrWhiteSpace(value)) { md.AppendLine($"- **{field}:** {value}"); }
        }

        md.AppendLine().AppendLine("## Angabe und Gliederung").AppendLine();
        if (!string.IsNullOrWhiteSpace(project.Preamble)) { md.AppendLine(project.Preamble.Trim()).AppendLine(); }

        foreach (var step in project.Steps)
        {
            md.AppendLine($"### {step.Number}. {step.Title}").AppendLine();
            md.AppendLine("**Aufgabenstellung:**").AppendLine();
            md.AppendLine(Or(step.Text, "_(kein Angabetext)_")).AppendLine();

            var stepFigures = figures.Where(f => f.Step.Id == step.Id).ToList();
            md.AppendLine("**Aufnahmen:**").AppendLine();
            if (stepFigures.Count == 0) { md.AppendLine("_(keine)_").AppendLine(); }
            foreach (var f in stepFigures)
            {
                var path = f.Exists ? $"`bilder/{f.ExportName}`" : "_(Bilddatei fehlt)_";
                md.AppendLine($"- **Abbildung {f.Number}** – {path}");
                md.AppendLine($"  - Unterschrift: {Or(f.Capture.Caption, "_(noch keine)_")}");
                if (!string.IsNullOrWhiteSpace(f.Capture.WindowTitle)) { md.AppendLine($"  - Fenster: {f.Capture.WindowTitle}"); }
                if (!string.IsNullOrWhiteSpace(f.Capture.ProcessName)) { md.AppendLine($"  - Programm: {f.Capture.ProcessName}"); }
                md.AppendLine($"  - Zeit: {f.Capture.Taken:yyyy-MM-dd HH:mm:ss}");
                if (!string.IsNullOrWhiteSpace(f.Capture.OcrText))
                {
                    var text = f.Capture.OcrText.Trim();
                    var fence = new string('`', Math.Max(3, LongestBacktickRun(text) + 1));
                    md.AppendLine("  - Erkannter Text:").AppendLine().AppendLine(fence).AppendLine(text).AppendLine(fence);
                }
            }

            md.AppendLine();
            if (step.Blocks.Count > 0)
            {
                md.AppendLine("**Textblöcke (Befehle, Konfigurationen, Ausgaben):**").AppendLine();
                foreach (var block in step.Blocks)
                {
                    var text = block.Text.Trim();
                    var fence = new string('`', Math.Max(3, LongestBacktickRun(text) + 1));
                    md.AppendLine(fence).AppendLine(text).AppendLine(fence).AppendLine();
                }
            }

            md.AppendLine("**Notizen:**").AppendLine();
            if (step.Notes.Count == 0) { md.AppendLine("_(keine)_"); }
            foreach (var note in step.Notes)
            {
                var done = note.Kind == NoteKind.Todo ? (note.Done ? " (erledigt)" : " (OFFEN)") : "";
                md.AppendLine($"- [{KindName(note.Kind)}]{done} {note.Text}");
            }

            md.AppendLine();
        }

        md.AppendLine("## Software und Geräte").AppendLine();
        if (project.Software.Count == 0) { md.AppendLine("_(keine Einträge)_"); }
        else
        {
            md.AppendLine("| Name | Version | Gerät |").AppendLine("|---|---|---|");
            foreach (var sw in project.Software)
            {
                md.AppendLine($"| {Cell(sw.Name)} | {Or(Cell(sw.Version), "**FEHLT**")} | {Cell(sw.Device)} |");
            }
        }

        return md.ToString();
    }

    public static string KindName(NoteKind kind) => kind switch
    {
        NoteKind.Observation => "Beobachtung",
        NoteKind.Problem => "Problem",
        NoteKind.Cause => "Ursache",
        NoteKind.Solution => "Lösung",
        NoteKind.Todo => "To-do",
        _ => kind.ToString(),
    };

    private static string Or(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;

    private static string Cell(string? value) => (value ?? "").Replace("|", "\\|", StringComparison.Ordinal);

    private static int LongestBacktickRun(string text)
    {
        int best = 0, run = 0;
        foreach (var ch in text)
        {
            run = ch == '`' ? run + 1 : 0;
            best = Math.Max(best, run);
        }

        return best;
    }

    private static void AddText(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private const string Prompt = """
        # Auftrag: Laborprotokoll schreiben

        Schreibe aus dem Material in `protokoll.md` und den Bildern in `bilder/` ein vollständiges Laborprotokoll
        auf Deutsch, sachlich und in der Vergangenheitsform („Es wurde …“).

        ## Gliederung
        1. Deckblatt (Daten aus „Deckblatt“)
        2. Inhaltsverzeichnis
        3. Pro Punkt der Angabe eine Überschrift mit den Unterpunkten
           **Aufgabenstellung** (Angabetext), **Ausarbeitung** und – nur wenn Probleme notiert sind –
           **Probleme und Lösungen** (Problem, Ursache, Lösung).
        4. Abbildungsverzeichnis am Ende

        ## Regeln
        - Jede Abbildung heißt „Abbildung N“ und hat die Unterschrift aus der Datei (du darfst sie verbessern).
          Verweise im Text auf jede Abbildung („siehe Abbildung 3“).
        - Jeder beschriebene Zustand wird mit einem Screenshot belegt. Fehlt ein Beleg, nenne es am Ende unter „Lücken“.
        - Installierte Software mit **genauer Versionsnummer** angeben; fehlt eine, unter „Lücken“ melden.
        - Befehle und Konfigurationen in Codeblöcken (Monospace). Nutze den erkannten Text der Bilder dafür,
          aber **erfinde nichts**: Was nicht im Material steht, steht nicht im Protokoll.
        - Funktionstests sichtbar nachweisen (Befehl, Ausgabe, Bild).
        - Netzpläne müssen zur Realität passen (echte Gerätenamen, Netzadresse und Maske).

        ## Ausgabe
        Markdown. Bilder als `![Abbildung N: Unterschrift](bilder/<Dateiname>)` einbinden.
        Am Ende eine Liste „Lücken und Rückfragen“.
        """;
}
