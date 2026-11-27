using System.Text.Json;
using System.Text.RegularExpressions;

namespace Protokollant.Core.Captions;

public sealed record CaptureContext(string? WindowTitle, string? ProcessName, string? OcrText);

/// <summary>
/// Eine Regel: Passen alle angegebenen Muster (Regex), entsteht die Unterschrift aus dem Muster.
/// Platzhalter: <c>{title}</c> Fenstertitel, <c>{process}</c> Programmname,
/// <c>{match}</c> erste Gruppe (sonst gesamter Treffer) des ersten angegebenen Musters.
/// </summary>
public sealed class CaptionRule
{
    public string? Process { get; set; }
    public string? Title { get; set; }
    public string? Ocr { get; set; }
    public string Caption { get; set; } = "";
}

/// <summary>Einfache, selbst erweiterbare Regeln für Bildunterschrift-Vorschläge (JSON, Datei der Vorlage).</summary>
public sealed class CaptionRuleSet
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public List<CaptionRule> Rules { get; set; } = [];

    /// <summary>Wenige generische Beispiele, bewusst nicht themenspezifisch.</summary>
    public static CaptionRuleSet Default => new()
    {
        Rules =
        [
            new() { Process = "(?i)^(chrome|msedge|firefox|brave|opera)$", Caption = "Weboberfläche: {title}" },
            new() { Process = "(?i)^(WindowsTerminal|cmd|powershell|pwsh|putty|mintty|conhost)$", Caption = "Terminal: {title}" },
            new() { Process = "(?i)^explorer$", Caption = "Datei-Explorer: {title}" },
        ],
    };

    public static CaptionRuleSet FromJson(string json) =>
        JsonSerializer.Deserialize<CaptionRuleSet>(json, Json) ?? new CaptionRuleSet();

    public string ToJson() =>
        JsonSerializer.Serialize(this, new JsonSerializerOptions(Json) { WriteIndented = true });

    /// <summary>Erste passende Regel gewinnt. Ungültige Regex-Muster werden übersprungen.</summary>
    public string Suggest(CaptureContext context)
    {
        foreach (var rule in Rules)
        {
            if (TryApply(rule, context, out var caption))
            {
                return caption;
            }
        }

        return Fallback(context);
    }

    private static bool TryApply(CaptionRule rule, CaptureContext context, out string caption)
    {
        caption = "";
        string? firstMatch = null;

        foreach (var (pattern, input) in new[]
        {
            (rule.Process, context.ProcessName),
            (rule.Title, context.WindowTitle),
            (rule.Ocr, context.OcrText),
        })
        {
            if (string.IsNullOrEmpty(pattern))
            {
                continue;
            }

            Match match;
            try
            {
                match = Regex.Match(input ?? "", pattern, RegexOptions.CultureInvariant, Timeout);
            }
            catch (Exception ex) when (ex is ArgumentException or RegexMatchTimeoutException)
            {
                return false; // kaputtes Muster: Regel ignorieren
            }

            if (!match.Success)
            {
                return false;
            }

            firstMatch ??= match.Groups.Count > 1 ? match.Groups[1].Value : match.Value;
        }

        if (rule.Process is null && rule.Title is null && rule.Ocr is null)
        {
            return false; // Regel ohne Bedingung würde alles treffen
        }

        caption = rule.Caption
            .Replace("{title}", context.WindowTitle ?? "", StringComparison.Ordinal)
            .Replace("{process}", context.ProcessName ?? "", StringComparison.Ordinal)
            .Replace("{match}", firstMatch ?? "", StringComparison.Ordinal)
            .Trim();
        return caption.Length > 0;
    }

    private static string Fallback(CaptureContext context)
    {
        if (!string.IsNullOrWhiteSpace(context.WindowTitle))
        {
            return context.WindowTitle.Trim();
        }

        return string.IsNullOrWhiteSpace(context.ProcessName) ? "" : context.ProcessName.Trim();
    }
}
