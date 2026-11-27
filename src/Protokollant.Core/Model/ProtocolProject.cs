namespace Protokollant.Core.Model;

public enum NoteKind { Observation, Problem, Cause, Solution, Todo }

public sealed class Note
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public NoteKind Kind { get; set; } = NoteKind.Observation;
    public string Text { get; set; } = "";
    public DateTimeOffset Created { get; set; } = DateTimeOffset.Now;
    /// <summary>Nur für To-dos: erledigt?</summary>
    public bool Done { get; set; }
}

public sealed class Capture
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Pfad der Bilddatei relativ zum Projektordner, z. B. <c>bilder/20261127-141501.png</c>.</summary>
    public string File { get; set; } = "";
    public DateTimeOffset Taken { get; set; } = DateTimeOffset.Now;
    public string? WindowTitle { get; set; }
    public string? ProcessName { get; set; }
    public string? OcrText { get; set; }
    /// <summary>Bildunterschrift (leer = noch keine).</summary>
    public string Caption { get; set; } = "";
}

/// <summary>Kopierter Text (Befehl, Konfiguration, Ausgabe); erscheint im Protokoll in Monospace.</summary>
public sealed class TextBlock
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset Taken { get; set; } = DateTimeOffset.Now;
    public string Text { get; set; } = "";
}

/// <summary>Ein Punkt der Angabe.</summary>
public sealed class Step
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Nummer wie in der Angabe, z. B. "1", "2.1", "3a".</summary>
    public string Number { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>Angabetext (wird im Protokoll zur „Aufgabenstellung“).</summary>
    public string Text { get; set; } = "";
    public List<Capture> Captures { get; set; } = [];
    public List<Note> Notes { get; set; } = [];
    public List<TextBlock> Blocks { get; set; } = [];
}

public sealed class SoftwareEntry
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Device { get; set; } = "";
}

public static class CoverFields
{
    public const string ExerciseNumber = "Übungsnummer";
    public const string Title = "Titel";
    public const string Names = "Namen";
    public const string Class = "Klasse";
    public const string Group = "Gruppe";
    public const string DueDate = "Abgabedatum";
    public const string Teacher = "Lehrer";
    public const string OperatingSystem = "Betriebssystem";

    public static readonly string[] All =
        [ExerciseNumber, Title, Names, Class, Group, DueDate, Teacher, OperatingSystem];

    /// <summary>Standardmäßig Pflicht für den Abgabe-Check.</summary>
    public static readonly string[] Required = [ExerciseNumber, Title, Names, Class, DueDate, Teacher];
}

public sealed class ProtocolProject
{
    public int SchemaVersion { get; set; } = 1;
    public string Title { get; set; } = "";
    public Dictionary<string, string> Cover { get; set; } = [];
    public List<Step> Steps { get; set; } = [];
    public List<SoftwareEntry> Software { get; set; } = [];
    public Guid? CurrentStepId { get; set; }
    /// <summary>Angabetext vor dem ersten Punkt (Einleitung), falls vorhanden.</summary>
    public string Preamble { get; set; } = "";

    public string CoverValue(string key) => Cover.TryGetValue(key, out var v) ? v : "";
}
