using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Protokollant.Core.Model;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace Protokollant.Export;

/// <summary>
/// Word-Export (.docx) nach der Standardvorlage – ohne installiertes Word.
/// Deckblatt, Inhaltsverzeichnis (Word-Feld), pro Punkt Überschrift mit „Aufgabenstellung“, „Ausarbeitung“
/// und ggf. „Probleme und Lösungen“, nummerierte Abbildungen mit Unterschrift (SEQ-Felder),
/// Abbildungsverzeichnis, Kopfzeile (Titel | Klasse) und Fußzeile (Name | Seite X von Y), jeweils mit Trennlinie.
/// Die Felder werden beim Öffnen in Word aktualisiert.
/// </summary>
public static class WordExporter
{
    private const int TextWidthTwips = 9072;                 // A4 abzüglich 2 × 2,5 cm Rand
    private const long MaxWidthEmu = 5_580_000;              // 15,5 cm
    private const long MaxHeightEmu = 4_320_000;             // 12 cm
    private const long EmuPerPixel = 9525;                   // 96 dpi

    public static void Export(ProtocolProject project, string projectFolder, string docxPath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(docxPath));
        if (!string.IsNullOrEmpty(directory)) { Directory.CreateDirectory(directory); }

        using var doc = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        main.Document = new Document();
        var body = main.Document.AppendChild(new Body());

        main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(StylesXml);
        main.AddNewPart<DocumentSettingsPart>().Settings =
            new Settings(new UpdateFieldsOnOpen { Val = true });

        var figures = Figures.Build(project, projectFolder);
        var title = FirstNonEmpty(project.CoverValue(CoverFields.Title), project.Title, "Laborprotokoll");

        foreach (var element in BuildCover(project, title)) { body.Append(element); }
        foreach (var element in BuildToc(project)) { body.Append(element); }

        uint imageId = 1;
        foreach (var step in project.Steps)
        {
            foreach (var element in BuildStep(main, step, figures, ref imageId)) { body.Append(element); }
        }

        foreach (var element in BuildFigureList(figures)) { body.Append(element); }

        body.Append(BuildSection(main, title, project.CoverValue(CoverFields.Class), project.CoverValue(CoverFields.Names)));
        main.Document.Save();
    }

    // ---- Deckblatt ---------------------------------------------------------------

    private static IEnumerable<OpenXmlElement> BuildCover(ProtocolProject project, string title)
    {
        yield return Para("Title", Run(title));

        var exercise = project.CoverValue(CoverFields.ExerciseNumber);
        if (!string.IsNullOrWhiteSpace(exercise)) { yield return Para("Subtitle", Run($"Übung {exercise}")); }

        var table = new Table(new TableProperties(
            new TableWidth { Width = TextWidthTwips.ToString(), Type = TableWidthUnitValues.Dxa },
            new TableLayout { Type = TableLayoutValues.Fixed }));
        table.Append(new TableGrid(new GridColumn { Width = "2400" }, new GridColumn { Width = "6672" }));

        foreach (var field in new[] { CoverFields.Names, CoverFields.Class, CoverFields.Group, CoverFields.DueDate, CoverFields.Teacher, CoverFields.OperatingSystem })
        {
            var value = project.CoverValue(field);
            if (!string.IsNullOrWhiteSpace(value)) { table.Append(CoverRow(field + ":", [value])); }
        }

        if (project.Software.Count > 0)
        {
            table.Append(CoverRow("Verwendete Software:", project.Software.Select(s =>
                $"{s.Name} {s.Version}".Trim() + (string.IsNullOrWhiteSpace(s.Device) ? "" : $" ({s.Device})")).ToList()));
        }

        if (table.Elements<TableRow>().Any()) { yield return table; }
    }

    private static TableRow CoverRow(string label, IReadOnlyList<string> values)
    {
        var right = new TableCell(new TableCellProperties(new TableCellWidth { Width = "6672", Type = TableWidthUnitValues.Dxa }));
        foreach (var v in values) { right.Append(Para("Normal", Run(v))); }

        return new TableRow(
            new TableCell(
                new TableCellProperties(new TableCellWidth { Width = "2400", Type = TableWidthUnitValues.Dxa }),
                Para("Normal", Bold(label))),
            right);
    }

    // ---- Inhaltsverzeichnis --------------------------------------------------------

    private static IEnumerable<OpenXmlElement> BuildToc(ProtocolProject project)
    {
        yield return Para("TOCHeading", Run("Inhaltsverzeichnis"));
        var entries = project.Steps.Select(s => $"{s.Number}. {s.Title}").ToList();
        foreach (var p in FieldParagraphs("TOC1", " TOC \\o \"1-1\" \\h \\z \\u ", entries,
                     "Das Inhaltsverzeichnis wird beim Öffnen in Word aktualisiert.")) { yield return p; }
    }

    private static IEnumerable<OpenXmlElement> BuildFigureList(IReadOnlyList<Figure> figures)
    {
        yield return Para("TOCHeading", Run("Abbildungsverzeichnis"));
        var entries = figures.Select(f => $"Abbildung {f.Number}: {f.Capture.Caption}").ToList();
        foreach (var p in FieldParagraphs("TableofFigures", " TOC \\h \\z \\c \"Abbildung\" ", entries,
                     "Keine Abbildungen vorhanden.")) { yield return p; }
    }

    /// <summary>Ein Feld über mehrere Absätze: Anfang im ersten, Ende im letzten, vorbefülltes Ergebnis dazwischen.</summary>
    private static IEnumerable<Paragraph> FieldParagraphs(string style, string instruction, IReadOnlyList<string> entries, string emptyText)
    {
        var texts = entries.Count == 0 ? [emptyText] : entries;
        for (var i = 0; i < texts.Count; i++)
        {
            var p = Para(style);
            if (i == 0)
            {
                p.Append(FieldChar(FieldCharValues.Begin), InstructionRun(instruction), FieldChar(FieldCharValues.Separate));
            }

            p.Append(Run(texts[i]));
            if (i == texts.Count - 1) { p.Append(FieldChar(FieldCharValues.End)); }
            yield return p;
        }
    }

    // ---- Punkte ----------------------------------------------------------------------

    private static IEnumerable<OpenXmlElement> BuildStep(MainDocumentPart main, Step step, IReadOnlyList<Figure> figures, ref uint imageId)
    {
        var result = new List<OpenXmlElement>
        {
            Para("Heading1", Run($"{step.Number}. {step.Title}".Trim())),
            Para("Heading2", Run("Aufgabenstellung")),
        };

        if (string.IsNullOrWhiteSpace(step.Text)) { result.Add(Para("BodyText", Run("(keine Angabe)"))); }
        else { foreach (var line in Lines(step.Text)) { result.Add(Para("BodyText", Run(line))); } }

        result.Add(Para("Heading2", Run("Ausarbeitung")));

        // Belege, Textblöcke und Beobachtungen in der Reihenfolge, in der sie entstanden sind.
        var stepFigures = figures.Where(f => f.Step.Id == step.Id).ToList();
        var added = new List<(DateTimeOffset, List<OpenXmlElement>)>();
        foreach (var f in stepFigures)
        {
            added.Add((f.Capture.Taken, FigureElements(main, f, ref imageId)));
        }

        foreach (var block in step.Blocks)
        {
            added.Add((block.Taken, [.. Lines(block.Text, keepEmpty: true).Select(l => Para("Code", Run(l)))]));
        }

        foreach (var note in step.Notes.Where(n => n.Kind == NoteKind.Observation))
        {
            added.Add((note.Created, [.. Lines(note.Text).Select(l => Para("BodyText", Run(l)))]));
        }

        foreach (var (_, elements) in added.OrderBy(a => a.Item1)) { result.AddRange(elements); }

        var issues = step.Notes.Where(n => n.Kind is NoteKind.Problem or NoteKind.Cause or NoteKind.Solution).ToList();
        if (issues.Count > 0)
        {
            result.Add(Para("Heading2", Run("Probleme und Lösungen")));
            foreach (var note in issues)
            {
                var label = note.Kind switch { NoteKind.Problem => "Problem: ", NoteKind.Cause => "Ursache: ", _ => "Lösung: " };
                result.Add(Para("BodyText", Bold(label), Run(note.Text)));
            }
        }

        return result;
    }

    private static List<OpenXmlElement> FigureElements(MainDocumentPart main, Figure figure, ref uint imageId)
    {
        var elements = new List<OpenXmlElement>();
        if (figure.Exists)
        {
            elements.Add(ImageParagraph(main, figure, imageId++));
        }
        else
        {
            elements.Add(Para("BodyText", Run($"[Bilddatei fehlt: {figure.Capture.File}]")));
        }

        var caption = Para("Caption", Run("Abbildung "));
        caption.Append(FieldChar(FieldCharValues.Begin), InstructionRun(" SEQ Abbildung \\* ARABIC "),
            FieldChar(FieldCharValues.Separate), Run(figure.Number.ToString()), FieldChar(FieldCharValues.End));
        caption.Append(Run(string.IsNullOrWhiteSpace(figure.Capture.Caption) ? "" : ": " + figure.Capture.Caption));
        elements.Add(caption);
        return elements;
    }

    private static Paragraph ImageParagraph(MainDocumentPart main, Figure figure, uint id)
    {
        var ext = Path.GetExtension(figure.SourcePath).ToLowerInvariant();
        var part = main.AddImagePart(ext is ".jpg" or ".jpeg" ? ImagePartType.Jpeg : ImagePartType.Png);
        using (var stream = File.OpenRead(figure.SourcePath)) { part.FeedData(stream); }
        var relationshipId = main.GetIdOfPart(part);

        var (cx, cy) = ImageSize.ToEmu(figure.SourcePath, MaxWidthEmu, MaxHeightEmu, EmuPerPixel);
        var name = $"Abbildung {figure.Number}";

        var inline = new DW.Inline(
            new DW.Extent { Cx = cx, Cy = cy },
            new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
            new DW.DocProperties { Id = id, Name = name, Description = name },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(new PIC.Picture(
                new PIC.NonVisualPictureProperties(
                    new PIC.NonVisualDrawingProperties { Id = 0U, Name = name },
                    new PIC.NonVisualPictureDrawingProperties()),
                new PIC.BlipFill(new A.Blip { Embed = relationshipId }, new A.Stretch(new A.FillRectangle())),
                new PIC.ShapeProperties(
                    new A.Transform2D(new A.Offset { X = 0L, Y = 0L }, new A.Extents { Cx = cx, Cy = cy }),
                    new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
        {
            DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U,
        };

        // Bild bleibt mit der Unterschrift zusammen (Absatz „Bild“ hat „Mit nächstem Absatz“).
        return new Paragraph(
            new ParagraphProperties(new KeepNext(), new Justification { Val = JustificationValues.Center }),
            new DocumentFormat.OpenXml.Wordprocessing.Run(new Drawing(inline)));
    }

    // ---- Abschnitt mit Kopf- und Fußzeile ----------------------------------------------

    private static SectionProperties BuildSection(MainDocumentPart main, string title, string schoolClass, string names)
    {
        var header = main.AddNewPart<HeaderPart>();
        header.Header = new Header(TabbedLine("Header", Clean(title), Clean(schoolClass), bottomBorder: true));
        var emptyHeader = main.AddNewPart<HeaderPart>();
        emptyHeader.Header = new Header(Para("Header"));

        var footerLine = TabbedLine("Footer", Clean(names), "", bottomBorder: false);
        footerLine.Append(Run("Seite "));
        footerLine.Append(FieldChar(FieldCharValues.Begin), InstructionRun(" PAGE "), FieldChar(FieldCharValues.Separate), Run("1"), FieldChar(FieldCharValues.End));
        footerLine.Append(Run(" von "));
        footerLine.Append(FieldChar(FieldCharValues.Begin), InstructionRun(" NUMPAGES "), FieldChar(FieldCharValues.Separate), Run("1"), FieldChar(FieldCharValues.End));
        var footer = main.AddNewPart<FooterPart>();
        footer.Footer = new Footer(footerLine);
        var emptyFooter = main.AddNewPart<FooterPart>();
        emptyFooter.Footer = new Footer(Para("Footer"));

        // Deckblatt (erste Seite) ohne Kopf- und Fußzeile.
        return new SectionProperties(
            new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(header) },
            new HeaderReference { Type = HeaderFooterValues.First, Id = main.GetIdOfPart(emptyHeader) },
            new FooterReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(footer) },
            new FooterReference { Type = HeaderFooterValues.First, Id = main.GetIdOfPart(emptyFooter) },
            new PageSize { Width = 11906U, Height = 16838U },
            new PageMargin { Top = 1417, Right = 1417U, Bottom = 1417, Left = 1417U, Header = 708U, Footer = 708U, Gutter = 0U },
            new TitlePage());
    }

    /// <summary>Zeile „links … rechts“ mit Rechts-Tabstopp am Textrand und Trennlinie unten (Kopf) bzw. oben (Fuß).</summary>
    private static Paragraph TabbedLine(string style, string left, string right, bool bottomBorder)
    {
        var props = new ParagraphProperties(new ParagraphStyleId { Val = style });
        var border = new ParagraphBorders();
        if (bottomBorder) { border.Append(new BottomBorder { Val = BorderValues.Single, Size = 6U, Space = 4U, Color = "808080" }); }
        else { border.Append(new TopBorder { Val = BorderValues.Single, Size = 6U, Space = 4U, Color = "808080" }); }
        props.Append(border);
        props.Append(new Tabs(new TabStop { Val = TabStopValues.Right, Position = TextWidthTwips }));

        var p = new Paragraph(props);
        p.Append(Run(left));
        p.Append(new DocumentFormat.OpenXml.Wordprocessing.Run(new TabChar()));
        if (right.Length > 0) { p.Append(Run(right)); }
        return p;
    }

    // ---- Bausteine ---------------------------------------------------------------------

    private static Paragraph Para(string style, params OpenXmlElement[] children)
    {
        var p = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = style }));
        foreach (var child in children) { p.Append(child); }
        return p;
    }

    private static DocumentFormat.OpenXml.Wordprocessing.Run Run(string text) =>
        new(new Text(Clean(text)) { Space = SpaceProcessingModeValues.Preserve });

    private static DocumentFormat.OpenXml.Wordprocessing.Run Bold(string text) =>
        new(new RunProperties(new Bold()), new Text(Clean(text)) { Space = SpaceProcessingModeValues.Preserve });

    private static DocumentFormat.OpenXml.Wordprocessing.Run FieldChar(FieldCharValues type) =>
        new(new FieldChar { FieldCharType = type });

    private static DocumentFormat.OpenXml.Wordprocessing.Run InstructionRun(string instruction) =>
        new(new FieldCode(instruction) { Space = SpaceProcessingModeValues.Preserve });

    private static IEnumerable<string> Lines(string text, bool keepEmpty = false) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select(l => l.TrimEnd())
            .Where(l => keepEmpty || l.Length > 0);

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";

    /// <summary>Entfernt Zeichen, die in XML verboten sind (kommen z. B. in OCR-Text vor).</summary>
    internal static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) { return ""; }
        return string.Concat(text.Where(c => c is '\t' or '\n' or '\r' || (c >= ' ' && c != (char)0xFFFE && c != (char)0xFFFF)));
    }

    private const string StylesXml = """
        <w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
          <w:docDefaults>
            <w:rPrDefault><w:rPr><w:rFonts w:ascii="Calibri" w:hAnsi="Calibri" w:eastAsia="Calibri" w:cs="Calibri"/><w:sz w:val="22"/><w:szCs w:val="22"/><w:lang w:val="de-DE" w:eastAsia="de-DE" w:bidi="ar-SA"/></w:rPr></w:rPrDefault>
            <w:pPrDefault><w:pPr><w:spacing w:after="120" w:line="276" w:lineRule="auto"/></w:pPr></w:pPrDefault>
          </w:docDefaults>
          <w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style>
          <w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/><w:basedOn w:val="Normal"/><w:next w:val="BodyText"/><w:uiPriority w:val="9"/><w:qFormat/>
            <w:pPr><w:keepNext/><w:keepLines/><w:pageBreakBefore/><w:spacing w:before="0" w:after="240"/><w:outlineLvl w:val="0"/></w:pPr>
            <w:rPr><w:b/><w:bCs/><w:sz w:val="32"/><w:szCs w:val="32"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:styleId="Heading2"><w:name w:val="heading 2"/><w:basedOn w:val="Normal"/><w:next w:val="BodyText"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/>
            <w:pPr><w:keepNext/><w:keepLines/><w:spacing w:before="240" w:after="80"/><w:outlineLvl w:val="1"/></w:pPr>
            <w:rPr><w:b/><w:bCs/><w:sz w:val="26"/><w:szCs w:val="26"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:styleId="BodyText"><w:name w:val="Body Text"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="1"/><w:qFormat/>
            <w:pPr><w:ind w:left="454"/></w:pPr></w:style>
          <w:style w:type="paragraph" w:styleId="Title"><w:name w:val="Title"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="10"/><w:qFormat/>
            <w:pPr><w:spacing w:before="2400" w:after="240"/><w:jc w:val="center"/></w:pPr><w:rPr><w:b/><w:bCs/><w:sz w:val="56"/><w:szCs w:val="56"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:styleId="Subtitle"><w:name w:val="Subtitle"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="11"/><w:qFormat/>
            <w:pPr><w:spacing w:after="960"/><w:jc w:val="center"/></w:pPr><w:rPr><w:sz w:val="32"/><w:szCs w:val="32"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:styleId="Caption"><w:name w:val="caption"/><w:basedOn w:val="Normal"/><w:next w:val="BodyText"/><w:uiPriority w:val="35"/><w:unhideWhenUsed/><w:qFormat/>
            <w:pPr><w:keepLines/><w:spacing w:before="60" w:after="240"/><w:jc w:val="center"/></w:pPr><w:rPr><w:i/><w:iCs/><w:sz w:val="20"/><w:szCs w:val="20"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:customStyle="1" w:styleId="Code"><w:name w:val="Code"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="2"/><w:qFormat/>
            <w:pPr><w:keepLines/><w:pBdr><w:left w:val="single" w:sz="12" w:space="6" w:color="A6A6A6"/></w:pBdr><w:shd w:val="clear" w:color="auto" w:fill="F2F2F2"/><w:spacing w:after="0" w:line="240" w:lineRule="auto"/><w:ind w:left="567" w:right="113"/><w:contextualSpacing/></w:pPr>
            <w:rPr><w:rFonts w:ascii="Consolas" w:hAnsi="Consolas" w:cs="Consolas"/><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:styleId="TOCHeading"><w:name w:val="TOC Heading"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:qFormat/>
            <w:pPr><w:keepNext/><w:pageBreakBefore/><w:spacing w:after="240"/></w:pPr><w:rPr><w:b/><w:bCs/><w:sz w:val="32"/><w:szCs w:val="32"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:styleId="TOC1"><w:name w:val="toc 1"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:autoRedefine/><w:uiPriority w:val="39"/><w:unhideWhenUsed/>
            <w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="9062"/></w:tabs><w:spacing w:after="80"/></w:pPr></w:style>
          <w:style w:type="paragraph" w:styleId="TableofFigures"><w:name w:val="table of figures"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/>
            <w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="9062"/></w:tabs><w:spacing w:after="80"/></w:pPr></w:style>
          <w:style w:type="paragraph" w:styleId="Header"><w:name w:val="header"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/>
            <w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:sz w:val="20"/><w:szCs w:val="20"/></w:rPr></w:style>
          <w:style w:type="paragraph" w:styleId="Footer"><w:name w:val="footer"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/>
            <w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:sz w:val="20"/><w:szCs w:val="20"/></w:rPr></w:style>
        </w:styles>
        """;
}

/// <summary>Liest die Pixelgröße von PNG/JPEG aus dem Dateikopf (ohne Bildbibliothek) und skaliert auf die Seite.</summary>
internal static class ImageSize
{
    public static (long Cx, long Cy) ToEmu(string path, long maxWidth, long maxHeight, long emuPerPixel)
    {
        var (w, h) = TryRead(path) ?? (1024, 768); // unbekanntes Format: 4:3
        double cx = (double)w * emuPerPixel, cy = (double)h * emuPerPixel;
        var scale = Math.Min(1.0, Math.Min(maxWidth / cx, maxHeight / cy));
        return (Math.Max(1, (long)(cx * scale)), Math.Max(1, (long)(cy * scale)));
    }

    public static (int Width, int Height)? TryRead(string path)
    {
        try
        {
            using var s = File.OpenRead(path);
            var head = new byte[24];
            if (s.Read(head, 0, 24) < 24) { return null; }

            if (head[0] == 0x89 && head[1] == 0x50) // PNG: IHDR bei Offset 16
            {
                var w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
                var h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                return w > 0 && h > 0 ? (w, h) : null;
            }

            if (head[0] == 0xFF && head[1] == 0xD8) // JPEG: Marker SOFn suchen
            {
                s.Position = 2;
                while (s.Position < s.Length - 9)
                {
                    if (s.ReadByte() != 0xFF) { continue; }
                    int marker;
                    do { marker = s.ReadByte(); } while (marker == 0xFF);
                    if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                    {
                        var b = new byte[7];
                        if (s.Read(b, 0, 7) < 7) { return null; }
                        return ((b[5] << 8) | b[6], (b[3] << 8) | b[4]);
                    }

                    var len = (s.ReadByte() << 8) | s.ReadByte();
                    s.Position += Math.Max(0, len - 2);
                }
            }
        }
        catch (IOException) { }

        return null;
    }
}
