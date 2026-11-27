namespace Protokollant.Core.Tests;

public class AppPathsTests
{
    private static readonly string Tmp = Path.GetTempPath();

    [Fact]
    public void LogDirectory_is_DataRoot_logs()
    {
        var local = Path.Combine(Tmp, "local");
        var paths = new AppPaths(localAppDataRoot: local, documentsRoot: Path.Combine(Tmp, "docs"));

        Assert.Equal(Path.Combine(local, "Protokollant"), paths.DataRoot);
        Assert.Equal(Path.Combine(local, "Protokollant", "logs"), paths.LogDirectory);
    }

    [Fact]
    public void ProjectsRoot_is_Dokumente_Laborprotokolle()
    {
        var docs = Path.Combine(Tmp, "docs");
        var paths = new AppPaths(localAppDataRoot: Path.Combine(Tmp, "local"), documentsRoot: docs);

        Assert.Equal(Path.Combine(docs, "Laborprotokolle"), paths.ProjectsRoot);
    }

    [Fact]
    public void Paths_keep_spaces_and_umlauts()
    {
        var local = Path.Combine(Tmp, "Zoë Müller", "AppData", "Local");
        var docs = Path.Combine(Tmp, "Zoë Müller", "Dokumente");
        var paths = new AppPaths(local, docs);

        Assert.Equal(Path.Combine(local, "Protokollant", "logs"), paths.LogDirectory);
        Assert.Equal(Path.Combine(docs, "Laborprotokolle"), paths.ProjectsRoot);
        Assert.Contains("Zoë Müller", paths.LogDirectory);
    }

    [Fact]
    public void Default_ctor_resolves_nonempty_paths()
    {
        var paths = new AppPaths();

        Assert.False(string.IsNullOrWhiteSpace(paths.DataRoot));
        Assert.False(string.IsNullOrWhiteSpace(paths.LogDirectory));
        Assert.False(string.IsNullOrWhiteSpace(paths.ProjectsRoot));
    }
}
