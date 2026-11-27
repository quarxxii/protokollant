using System.Globalization;

namespace Protokollant.Core.Startup;

/// <summary>
/// Startparameter der App. Unbekannte oder unvollständige Parameter werden ignoriert,
/// ein Tippfehler in der Kommandozeile darf den Start nie verhindern.
/// </summary>
/// <param name="SmokeScreenshotPath">
/// Ist ein Pfad gesetzt, läuft die App im Smoke-Modus: Fenster zeigen, als PNG speichern, beenden.
/// </param>
/// <param name="SmokeDelay">Wartezeit vor dem Screenshot im Smoke-Modus.</param>
public sealed record StartupOptions(string? SmokeScreenshotPath, TimeSpan SmokeDelay)
{
    public const string SmokeScreenshotFlag = "--smoke-screenshot";
    public const string SmokeDelayFlag = "--smoke-delay-ms";

    private const int DefaultDelayMs = 1500;
    private const int MaxDelayMs = 60_000;

    public bool IsSmoke => SmokeScreenshotPath is not null;

    public static StartupOptions Parse(IReadOnlyList<string> args)
    {
        string? screenshotPath = null;
        var delayMs = DefaultDelayMs;

        for (var i = 0; i < args.Count; i++)
        {
            if (Is(args[i], SmokeScreenshotFlag)
                && TryGetValue(args, i, out var path)
                && !string.IsNullOrWhiteSpace(path))
            {
                screenshotPath = path;
                i++;
            }
            else if (Is(args[i], SmokeDelayFlag) && TryGetValue(args, i, out var delay))
            {
                delayMs = ParseDelayMs(delay);
                i++;
            }
        }

        return new StartupOptions(screenshotPath, TimeSpan.FromMilliseconds(delayMs));
    }

    private static bool Is(string arg, string flag) =>
        string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase);

    // Ein Wert darf nicht selbst wie ein Parameter („--…“) aussehen.
    private static bool TryGetValue(IReadOnlyList<string> args, int flagIndex, out string value)
    {
        var next = flagIndex + 1;
        if (next < args.Count && !args[next].StartsWith("--", StringComparison.Ordinal))
        {
            value = args[next];
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static int ParseDelayMs(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms)
            ? Math.Clamp(ms, 0, MaxDelayMs)
            : DefaultDelayMs;
}
