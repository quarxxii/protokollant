using Serilog;

namespace Protokollant.Core.Logging;

/// <summary>
/// Richtet das globale Logging (<see cref="Log.Logger"/>) ein.
/// Das Log darf die App nie am Start hindern: Ist das Zielverzeichnis nicht nutzbar,
/// wird nach <c>%TEMP%</c> ausgewichen, notfalls läuft die App ohne Datei-Log weiter.
/// </summary>
public static class LogSetup
{
    private const string FileNamePattern = "protokollant-.log"; // Serilog hängt das Datum an
    private const int RetainedFiles = 14;
    private const string OutputTemplate =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}";

    /// <summary>
    /// Startet das Logging. Gibt das tatsächlich verwendete Verzeichnis zurück
    /// oder <c>null</c>, wenn gar kein Datei-Log möglich war. Wirft nie.
    /// </summary>
    public static string? Init(string logDirectory)
    {
        foreach (var directory in new[] { logDirectory, FallbackDirectory() })
        {
            if (!TryPrepareDirectory(directory))
            {
                continue;
            }

            try
            {
                Log.Logger = new LoggerConfiguration()
                    .MinimumLevel.Debug()
                    .WriteTo.File(
                        Path.Combine(directory, FileNamePattern),
                        rollingInterval: RollingInterval.Day,
                        retainedFileCountLimit: RetainedFiles,
                        shared: true,
                        outputTemplate: OutputTemplate)
                    .CreateLogger();
                return directory;
            }
            catch (Exception)
            {
                // nächster Kandidat
            }
        }

        Log.Logger = Serilog.Core.Logger.None;
        return null;
    }

    /// <summary>Schreibt gepufferte Einträge und gibt die Datei frei.</summary>
    public static void Shutdown() => Log.CloseAndFlush();

    private static string FallbackDirectory() =>
        Path.Combine(Path.GetTempPath(), AppPaths.AppFolderName, "logs");

    private static bool TryPrepareDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, $".schreibtest-{Guid.NewGuid():N}");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
