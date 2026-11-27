namespace Protokollant.Core;

/// <summary>
/// Zentrale Ablageorte der App. Reine Pfadlogik: legt nichts auf der Platte an.
/// Die Wurzeln sind für Tests überschreibbar.
/// </summary>
public sealed class AppPaths
{
    public const string AppFolderName = "Protokollant";
    public const string ProjectsFolderName = "Laborprotokolle";

    public AppPaths(string? localAppDataRoot = null, string? documentsRoot = null)
    {
        var local = localAppDataRoot
            ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var documents = documentsRoot
            ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        DataRoot = Path.Combine(local, AppFolderName);
        LogDirectory = Path.Combine(DataRoot, "logs");
        ProjectsRoot = Path.Combine(documents, ProjectsFolderName);
    }

    /// <summary>Programmdaten: <c>%LOCALAPPDATA%\Protokollant</c>.</summary>
    public string DataRoot { get; }

    /// <summary>Logdateien: <c>%LOCALAPPDATA%\Protokollant\logs</c>.</summary>
    public string LogDirectory { get; }

    /// <summary>Wurzel aller Protokoll-Projekte: <c>Dokumente\Laborprotokolle</c>.</summary>
    public string ProjectsRoot { get; }
}
