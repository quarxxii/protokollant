using System.IO.Compression;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Protokollant.Core.Model;
using Protokollant.Export;

namespace Protokollant.Export.Tests;

public sealed class ExportTests : IDisposable
{
    // 1×1-PNG, gültig
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private readonly string _root = Path.Combine(Path.GetTempPath(), "protokollant-tests", Guid.NewGuid().ToString("N"));
    private string Folder => Path.Combine(_root, "Übung 1");

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private ProtocolProject Sample(bool withMissingImage = false)
    {
        Directory.CreateDirectory(Path.Combine(Folder, "bilder"));
        File.WriteAllBytes(Path.Combine(Folder, "bilder", "a.png"), Png);
        File.WriteAllBytes(Path.Combine(Folder, "bilder", "b.png"), Png);

        var t0 = new DateTimeOffset(2026, 11, 27, 14, 0, 0, TimeSpan.Zero);
        var p = new ProtocolProject
        {
            Title = "Router einrichten",
            Cover =
            {
                [CoverFields.ExerciseNumber] = "4", [CoverFields.Title] = "Router einrichten",
                [CoverFields.Names] = "Zoë Müller", [CoverFields.Class] = "3ISB2", [CoverFields.Teacher] = "Prof. Beispiel",
            },
            Software = [new SoftwareEntry { Name = "Wireshark", Version = "4.4.2", Device = "PC1" }],
        };
        var s1 = new Step { Number = "1", Title = "Planung <&> Netz", Text = "Plane das Netz.\nMit 2 Subnetzen." };
        s1.Captures.Add(new Capture { File = "bilder/a.png", Caption = "Netzplan", Taken = t0.AddMinutes(1), OcrText = "ignoriert" });
        s1.Blocks.Add(new TextBlock { Text = "ip addr show\n  eth0: 10.0.0.1/24\u0001", Taken = t0.AddMinutes(2) });
        s1.Notes.Add(new Note { Kind = NoteKind.Observation, Text = "Ping funktioniert.", Created = t0.AddMinutes(3) });
        s1.Notes.Add(new Note { Kind = NoteKind.Problem, Text = "Kein Gateway" });
        s1.Notes.Add(new Note { Kind = NoteKind.Solution, Text = "Gateway gesetzt" });
        var s2 = new Step { Number = "2", Title = "Test" };
        s2.Captures.Add(new Capture { File = "bilder/b.png", Caption = "Ping-Test", Taken = t0.AddMinutes(5) });
        if (withMissingImage) { s2.Captures.Add(new Capture { File = "bilder/fehlt.png", Caption = "Weg" }); }
        p.Steps.AddRange([s1, s2]);
        return p;
    }

    /// <summary>Sichtbarer Text eines Absatzes (ohne Feldcodes wie „ SEQ Abbildung “).</summary>
    private static string Visible(Paragraph p) => string.Concat(p.Descendants<Text>().Select(t => t.Text));

    private static List<string> Validate(string docx)
    {
        using var doc = WordprocessingDocument.Open(docx, false);
        return [.. new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Microsoft365)
            .Validate(doc).Select(e => $"{e.Description} @ {e.Path?.XPath}")];
    }

    // ---- Word ----------------------------------------------------------------------

    [Fact]
    public void Docx_is_valid_openxml()
    {
        var path = Path.Combine(_root, "p.docx");
        WordExporter.Export(Sample(), Folder, path);

        Assert.Empty(Validate(path));
    }

    [Fact]
    public void Docx_has_structure_header_footer_figures_and_lists()
    {
        var path = Path.Combine(_root, "p.docx");
        WordExporter.Export(Sample(), Folder, path);

        using var doc = WordprocessingDocument.Open(path, false);
        var main = doc.MainDocumentPart!;
        var body = main.Document!.Body!;
        string Style(Paragraph p) => p.ParagraphProperties?.ParagraphStyleId?.Val?.Value ?? "";
        var texts = body.Descendants<Paragraph>().Select(p => (Style(p), Visible(p))).ToList();

        Assert.Equal(2, texts.Count(t => t.Item1 == "Heading1"));
        Assert.Contains(("Heading1", "1. Planung <&> Netz"), texts);
        Assert.Equal(2, texts.Count(t => t is ("Heading2", "Aufgabenstellung")));
        Assert.Equal(2, texts.Count(t => t is ("Heading2", "Ausarbeitung")));
        Assert.Single(texts, t => t is ("Heading2", "Probleme und Lösungen")); // nur Punkt 1 hat Probleme
        Assert.Contains(("TOCHeading", "Inhaltsverzeichnis"), texts);
        Assert.Contains(("TOCHeading", "Abbildungsverzeichnis"), texts);
        Assert.Contains(("Caption", "Abbildung 1: Netzplan"), texts);
        Assert.Contains(("Caption", "Abbildung 2: Ping-Test"), texts);
        Assert.Contains(("TableofFigures", "Abbildung 2: Ping-Test"), texts);

        var instructions = body.Descendants<FieldCode>().Select(f => f.Text).ToList();
        Assert.Equal(2, instructions.Count(i => i.Contains("SEQ Abbildung")));
        Assert.Contains(instructions, i => i.Contains("TOC") && i.Contains("\\o"));
        Assert.Contains(instructions, i => i.Contains("TOC") && i.Contains("\\c \"Abbildung\""));

        // Befehle in Monospace-Absatzformat; ungültiges Steuerzeichen wurde entfernt
        var code = texts.Where(t => t.Item1 == "Code").Select(t => t.Item2).ToList();
        Assert.Equal(["ip addr show", "  eth0: 10.0.0.1/24"], code);

        Assert.Equal(2, main.ImageParts.Count());
        Assert.True(main.DocumentSettingsPart!.Settings!.Elements<UpdateFieldsOnOpen>().Single().Val!.Value);

        var headerText = string.Concat(main.HeaderParts.Select(h => h.Header!.InnerText));
        Assert.Contains("Router einrichten", headerText);
        Assert.Contains("3ISB2", headerText);
        var footerXml = string.Concat(main.FooterParts.Select(f => f.Footer!.InnerXml));
        Assert.Contains("Zoë Müller", footerXml);
        Assert.Contains(" PAGE ", footerXml);
        Assert.Contains(" NUMPAGES ", footerXml);
        Assert.Contains("w:bottom", string.Concat(main.HeaderParts.Select(h => h.Header!.InnerXml))); // Trennlinie Kopf
        Assert.Contains("w:top", footerXml);                                                             // Trennlinie Fuß

        var sect = body.Elements<SectionProperties>().Single();
        Assert.NotNull(sect.GetFirstChild<TitlePage>()); // Deckblatt ohne Kopf-/Fußzeile
    }

    [Fact]
    public void Observations_blocks_and_figures_follow_time_order()
    {
        var path = Path.Combine(_root, "p.docx");
        WordExporter.Export(Sample(), Folder, path);

        using var doc = WordprocessingDocument.Open(path, false);
        var order = doc.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>()
            .Select(Visible)
            .SkipWhile(t => t != "Ausarbeitung")
            .TakeWhile(t => t != "Probleme und Lösungen")
            .ToList();

        Assert.True(order.IndexOf("Abbildung 1: Netzplan") < order.IndexOf("ip addr show"));
        Assert.True(order.IndexOf("ip addr show") < order.IndexOf("Ping funktioniert."));
    }

    [Fact]
    public void Missing_image_file_does_not_break_export()
    {
        var path = Path.Combine(_root, "p.docx");
        WordExporter.Export(Sample(withMissingImage: true), Folder, path);

        Assert.Empty(Validate(path));
        using var doc = WordprocessingDocument.Open(path, false);
        Assert.Contains("Bilddatei fehlt", doc.MainDocumentPart!.Document!.Body!.InnerText);
    }

    [Fact]
    public void Empty_project_exports_valid_document()
    {
        var path = Path.Combine(_root, "leer.docx");
        WordExporter.Export(new ProtocolProject(), Folder, path);

        Assert.Empty(Validate(path));
    }

    // ---- Claude-Paket --------------------------------------------------------------

    [Fact]
    public void Claude_package_contains_markdown_prompt_and_named_images()
    {
        var zipPath = Path.Combine(_root, "paket.zip");
        ClaudePackageExporter.Export(Sample(), Folder, zipPath);

        using var zip = ZipFile.OpenRead(zipPath);
        var names = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("protokoll.md", names);
        Assert.Contains("PROMPT.md", names);
        Assert.Contains("bilder/1_planung-netz_Abb01.png", names);
        Assert.Contains("bilder/2_test_Abb02.png", names);

        string Read(string n) { using var r = new StreamReader(zip.GetEntry(n)!.Open()); return r.ReadToEnd(); }
        var md = Read("protokoll.md");
        Assert.Contains("Unterschrift: Netzplan", md);
        Assert.Contains("ignoriert", md);                 // erkannter Text
        Assert.Contains("[Problem] Kein Gateway", md);
        Assert.Contains("| Wireshark | 4.4.2 | PC1 |", md);
        Assert.Contains("ip addr show", md);              // Textblock
        Assert.Contains("**Klasse:** 3ISB2", md);
        Assert.Contains("erfinde nichts", Read("PROMPT.md"));
    }

    [Fact]
    public void Claude_package_survives_missing_image_and_backticks_in_ocr()
    {
        var p = Sample(withMissingImage: true);
        p.Steps[0].Captures[0].OcrText = "echo ```test```";
        var zipPath = Path.Combine(_root, "paket.zip");

        ClaudePackageExporter.Export(p, Folder, zipPath);

        using var zip = ZipFile.OpenRead(zipPath);
        using var reader = new StreamReader(zip.GetEntry("protokoll.md")!.Open());
        var md = reader.ReadToEnd();
        Assert.Contains("Bilddatei fehlt", md);
        Assert.Contains("````", md); // längerer Zaun, damit der Codeblock nicht vorzeitig endet
    }

    [Fact]
    public void Slug_resolves_umlauts_and_limits_length()
    {
        Assert.Equal("aerger-ueber-grosse-pakete", Figures.Slug("Ärger über große Pakete!"));
        Assert.True(Figures.Slug(new string('a', 100)).Length <= 40);
    }

    // ---- Bildersammlung ------------------------------------------------------------

    [Fact]
    public void Image_collection_embeds_images_and_escapes_html()
    {
        var p = Sample();
        p.Steps[0].Captures[0].Caption = "<script>alert(1)</script>";
        var htmlPath = Path.Combine(_root, "sammlung.html");

        ImageCollectionExporter.Export(p, Folder, htmlPath);

        var html = File.ReadAllText(htmlPath);
        Assert.Contains("data:image/png;base64,", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("Abbildung 2: Ping-Test", html);
    }
}
