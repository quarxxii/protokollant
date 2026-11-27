using Protokollant.Core.Model;

namespace Protokollant.Core.Checks;

public enum IssueKind
{
    StepWithoutCapture,
    CaptureWithoutCaption,
    SoftwareWithoutVersion,
    OpenTodo,
    ProblemWithoutSolution,
    IncompleteCover,
}

/// <param name="StepId">Punkt, zu dem die Oberfläche springen soll (falls zutreffend).</param>
/// <param name="ItemId">Aufnahme oder Notiz, zu der gesprungen werden soll (falls zutreffend).</param>
public sealed record CheckIssue(IssueKind Kind, string Message, Guid? StepId = null, Guid? ItemId = null);

/// <summary>Welche Prüfungen laufen und was auf dem Deckblatt Pflicht ist – Teil der Vorlage.</summary>
public sealed class CheckOptions
{
    public HashSet<IssueKind> Enabled { get; set; } = [.. Enum.GetValues<IssueKind>()];
    public List<string> RequiredCoverFields { get; set; } = [.. CoverFields.Required];
}

/// <summary>Abgabe-Check: liefert Hinweise, verbietet nichts.</summary>
public static class SubmissionCheck
{
    public static IReadOnlyList<CheckIssue> Run(ProtocolProject project, CheckOptions? options = null)
    {
        options ??= new CheckOptions();
        var issues = new List<CheckIssue>();

        if (options.Enabled.Contains(IssueKind.IncompleteCover))
        {
            foreach (var field in options.RequiredCoverFields)
            {
                if (string.IsNullOrWhiteSpace(project.CoverValue(field)))
                {
                    issues.Add(new(IssueKind.IncompleteCover, $"Deckblatt: „{field}“ fehlt."));
                }
            }
        }

        foreach (var step in project.Steps)
        {
            var label = $"Punkt {step.Number} ({step.Title})";

            if (options.Enabled.Contains(IssueKind.StepWithoutCapture) && step.Captures.Count == 0)
            {
                issues.Add(new(IssueKind.StepWithoutCapture, $"{label}: kein Screenshot als Beleg.", step.Id));
            }

            if (options.Enabled.Contains(IssueKind.CaptureWithoutCaption))
            {
                for (var i = 0; i < step.Captures.Count; i++)
                {
                    if (string.IsNullOrWhiteSpace(step.Captures[i].Caption))
                    {
                        issues.Add(new(IssueKind.CaptureWithoutCaption,
                            $"{label}: Bild {i + 1} hat keine Unterschrift.", step.Id, step.Captures[i].Id));
                    }
                }
            }

            if (options.Enabled.Contains(IssueKind.OpenTodo))
            {
                foreach (var todo in step.Notes.Where(n => n.Kind == NoteKind.Todo && !n.Done))
                {
                    issues.Add(new(IssueKind.OpenTodo, $"{label}: offenes To-do „{todo.Text}“.", step.Id, todo.Id));
                }
            }

            if (options.Enabled.Contains(IssueKind.ProblemWithoutSolution)
                && step.Notes.Any(n => n.Kind == NoteKind.Problem)
                && !step.Notes.Any(n => n.Kind == NoteKind.Solution))
            {
                var problem = step.Notes.First(n => n.Kind == NoteKind.Problem);
                issues.Add(new(IssueKind.ProblemWithoutSolution,
                    $"{label}: Problem ohne Lösung („{problem.Text}“).", step.Id, problem.Id));
            }
        }

        if (options.Enabled.Contains(IssueKind.SoftwareWithoutVersion))
        {
            foreach (var sw in project.Software.Where(s => string.IsNullOrWhiteSpace(s.Version)))
            {
                issues.Add(new(IssueKind.SoftwareWithoutVersion, $"Software „{sw.Name}“: Versionsnummer fehlt."));
            }
        }

        return issues;
    }
}
