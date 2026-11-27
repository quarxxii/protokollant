using System.Text.Json;
using Protokollant.Core.Captions;
using Protokollant.Core.Checks;
using Protokollant.Core.Model;
using Protokollant.Core.Storage;

namespace Protokollant.Core.Tests;

public sealed class ProjectLogicTests : IDisposable
{
    private readonly string _folder =
        Path.Combine(Path.GetTempPath(), "protokollant-tests", Guid.NewGuid().ToString("N"), "Übung 1");

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_folder)!, recursive: true); } catch (IOException) { }
    }

    private static ProtocolProject Sample()
    {
        var p = new ProtocolProject { Title = "Router", Cover = { [CoverFields.Class] = "3ISB2" } };
        var step = new Step { Number = "1", Title = "Planung" };
        step.Captures.Add(new Capture { File = "bilder/a.png", Caption = "Netzplan", OcrText = "ü ß" });
        step.Notes.Add(new Note { Kind = NoteKind.Problem, Text = "Ping geht nicht" });
        p.Steps.Add(step);
        p.Software.Add(new SoftwareEntry { Name = "Wireshark", Version = "4.4.2" });
        return p;
    }

    // ---- Speicher -------------------------------------------------------------

    [Fact]
    public void Save_and_load_roundtrip()
    {
        var p = Sample();
        ProjectStore.Save(p, _folder);

        var loaded = ProjectStore.Load(_folder);

        Assert.Equal("Router", loaded.Title);
        Assert.Equal("3ISB2", loaded.CoverValue(CoverFields.Class));
        Assert.Equal(NoteKind.Problem, loaded.Steps[0].Notes[0].Kind);
        Assert.Equal("ü ß", loaded.Steps[0].Captures[0].OcrText);
        Assert.Equal("4.4.2", loaded.Software[0].Version);
    }

    [Fact]
    public void Second_save_keeps_backup_and_no_temp_file()
    {
        var p = Sample();
        ProjectStore.Save(p, _folder);
        p.Title = "Neu";
        ProjectStore.Save(p, _folder);

        Assert.True(File.Exists(Path.Combine(_folder, "projekt.json.bak")));
        Assert.False(File.Exists(Path.Combine(_folder, "projekt.json.tmp")));
    }

    [Fact]
    public void Corrupt_main_file_falls_back_to_backup()
    {
        var p = Sample();
        ProjectStore.Save(p, _folder);
        p.Title = "Zweite Fassung";
        ProjectStore.Save(p, _folder);
        File.WriteAllText(Path.Combine(_folder, "projekt.json"), "{ kaputt"); // z. B. Absturz beim Schreiben

        var loaded = ProjectStore.Load(_folder);

        Assert.Equal("Router", loaded.Title); // Stand der vorherigen Speicherung
    }

    [Fact]
    public void Corrupt_file_without_backup_throws()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "projekt.json"), "{ kaputt");

        Assert.ThrowsAny<JsonException>(() => ProjectStore.Load(_folder));
    }

    // ---- Bildunterschrift-Regeln -----------------------------------------------

    [Fact]
    public void Default_rule_uses_process_and_title()
    {
        var caption = CaptionRuleSet.Default.Suggest(new CaptureContext("Router – Einstellungen", "msedge", null));

        Assert.Equal("Weboberfläche: Router – Einstellungen", caption);
    }

    [Fact]
    public void Custom_rule_with_ocr_match_group()
    {
        var rules = CaptionRuleSet.FromJson("""
            { "rules": [ { "ocr": "Version\\s+(\\d+\\.\\d+(?:\\.\\d+)?)", "caption": "Installierte Version {match}" } ] }
            """);

        Assert.Equal("Installierte Version 4.4.2", rules.Suggest(new CaptureContext("x", "y", "Wireshark Version 4.4.2 (Win64)")));
    }

    [Fact]
    public void Invalid_regex_is_skipped_and_fallback_is_title()
    {
        var rules = new CaptionRuleSet { Rules = [new CaptionRule { Title = "([unclosed", Caption = "never" }] };

        Assert.Equal("Fenstername", rules.Suggest(new CaptureContext("Fenstername", "p", null)));
    }

    [Fact]
    public void Rule_without_conditions_matches_nothing()
    {
        var rules = new CaptionRuleSet { Rules = [new CaptionRule { Caption = "immer" }] };

        Assert.Equal("", rules.Suggest(new CaptureContext(null, null, null)));
    }

    // ---- Abgabe-Check -----------------------------------------------------------

    [Fact]
    public void Check_reports_all_kinds_with_jump_targets()
    {
        var p = Sample();
        p.Steps[0].Captures[0].Caption = "";
        p.Steps[0].Notes.Add(new Note { Kind = NoteKind.Todo, Text = "Kabel prüfen" });
        p.Steps.Add(new Step { Number = "2", Title = "Leer" });
        p.Software.Add(new SoftwareEntry { Name = "PuTTY" });

        var issues = SubmissionCheck.Run(p);
        var kinds = issues.Select(i => i.Kind).ToHashSet();

        Assert.Contains(IssueKind.StepWithoutCapture, kinds);
        Assert.Contains(IssueKind.CaptureWithoutCaption, kinds);
        Assert.Contains(IssueKind.SoftwareWithoutVersion, kinds);
        Assert.Contains(IssueKind.OpenTodo, kinds);
        Assert.Contains(IssueKind.ProblemWithoutSolution, kinds);
        Assert.Contains(IssueKind.IncompleteCover, kinds);
        Assert.All(issues.Where(i => i.Kind is IssueKind.StepWithoutCapture or IssueKind.OpenTodo), i => Assert.NotNull(i.StepId));
    }

    [Fact]
    public void Solved_problem_and_done_todo_are_not_reported()
    {
        var p = Sample();
        p.Steps[0].Notes.Add(new Note { Kind = NoteKind.Solution, Text = "Gateway gesetzt" });
        p.Steps[0].Notes.Add(new Note { Kind = NoteKind.Todo, Text = "x", Done = true });

        var kinds = SubmissionCheck.Run(p).Select(i => i.Kind).ToHashSet();

        Assert.DoesNotContain(IssueKind.ProblemWithoutSolution, kinds);
        Assert.DoesNotContain(IssueKind.OpenTodo, kinds);
    }

    [Fact]
    public void Disabled_rules_do_not_run()
    {
        var p = new ProtocolProject { Steps = { new Step { Number = "1", Title = "A" } } };
        var options = new CheckOptions { Enabled = [IssueKind.StepWithoutCapture] };

        var issues = SubmissionCheck.Run(p, options);

        Assert.Equal(IssueKind.StepWithoutCapture, Assert.Single(issues).Kind);
    }
}
