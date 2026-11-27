using System.Text;
using System.Text.RegularExpressions;
using Protokollant.Core.Model;

namespace Protokollant.Core.Assignment;

public sealed record AssignmentParseResult(string Preamble, List<Step> Steps);

/// <summary>
/// Erkennt die nummerierten Punkte einer eingefügten Angabe
/// („1.“, „1)“, „2.1 Titel“, „Aufgabe 3:“, „a)“ unter einem Punkt).
/// Zeilen ohne Nummer gehören zum Text des vorherigen Punkts.
/// </summary>
public static class AssignmentParser
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);

    // „Aufgabe 3: Titel“ (Titel darf fehlen)
    private static readonly Regex Prefixed = new(
        @"^\s*(?:Aufgabe|Punkt|Teil|Task)\s+(?<num>\d{1,2}(?:\.\d{1,2}){0,2})\s*[\.\):\-–]?\s*(?<title>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);

    // „1. Titel“, „1) Titel“, „1: Titel“ – IP-Adressen (192.168.…) passen bewusst nicht
    private static readonly Regex Numbered = new(
        @"^\s*(?<num>\d{1,2}(?:\.\d{1,2}){0,2})\s*[\.\):]\s+(?<title>\S.*)$",
        RegexOptions.CultureInvariant, Timeout);

    // „2.1 Titel“ ohne Satzzeichen
    private static readonly Regex MultiLevel = new(
        @"^\s*(?<num>\d{1,2}(?:\.\d{1,2}){1,2})\s+(?<title>\S.*)$",
        RegexOptions.CultureInvariant, Timeout);

    // „a) Titel“ als Unterpunkt
    private static readonly Regex Lettered = new(
        @"^\s*(?<num>[a-z])\)\s+(?<title>\S.*)$",
        RegexOptions.CultureInvariant, Timeout);

    public static AssignmentParseResult Parse(string? text)
    {
        var lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var steps = new List<Step>();
        var preamble = new StringBuilder();
        var body = new StringBuilder();
        Step? current = null;
        string topLevel = "";

        void Flush()
        {
            if (current is not null)
            {
                current.Text = body.ToString().Trim();
            }

            body.Clear();
        }

        foreach (var line in lines)
        {
            if (TryHeading(line, topLevel, out var number, out var title))
            {
                Flush();
                current = new Step { Number = number, Title = title };
                steps.Add(current);
                if (!number.Contains('.', StringComparison.Ordinal) && char.IsDigit(number[^1]))
                {
                    topLevel = number;
                }

                continue;
            }

            (current is null ? preamble : body).AppendLine(line.TrimEnd());
        }

        Flush();

        if (steps.Count == 0)
        {
            var whole = (text ?? "").Trim();
            return new AssignmentParseResult("", whole.Length == 0
                ? []
                : [new Step { Number = "1", Title = "Aufgabe", Text = whole }]);
        }

        return new AssignmentParseResult(preamble.ToString().Trim(), steps);
    }

    private static bool TryHeading(string line, string topLevel, out string number, out string title)
    {
        foreach (var regex in new[] { Prefixed, Numbered, MultiLevel })
        {
            var m = regex.Match(line);
            if (m.Success)
            {
                number = m.Groups["num"].Value;
                title = m.Groups["title"].Value.Trim();
                if (title.Length == 0)
                {
                    title = $"Aufgabe {number}";
                }

                return true;
            }
        }

        var letter = Lettered.Match(line);
        if (letter.Success && topLevel.Length > 0)
        {
            number = topLevel + letter.Groups["num"].Value;
            title = letter.Groups["title"].Value.Trim();
            return true;
        }

        number = title = "";
        return false;
    }
}
