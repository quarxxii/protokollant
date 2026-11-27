using Protokollant.Core.Logging;
using Serilog;

namespace Protokollant.Core.Tests;

// Serilog.Log.Logger ist global: diese Tests dürfen nicht parallel laufen.
[Collection("Log")]
public sealed class LogSetupTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "protokollant-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        LogSetup.Shutdown();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* Aufräumen ist optional */ }
    }

    [Fact]
    public void Init_writes_message_to_file_in_given_directory()
    {
        var dir = Path.Combine(_root, "Zoë Müller", "logs");

        var used = LogSetup.Init(dir);
        Log.Information("Hallo Prüfung {Wert}", 42);
        LogSetup.Shutdown();

        Assert.Equal(dir, used);
        var file = Assert.Single(Directory.GetFiles(dir, "protokollant-*.log"));
        Assert.Contains("Hallo Prüfung 42", File.ReadAllText(file));
    }

    [Fact]
    public void Init_falls_back_to_temp_when_directory_cannot_be_created()
    {
        Directory.CreateDirectory(_root);
        var blocker = Path.Combine(_root, "ich-bin-eine-datei");
        File.WriteAllText(blocker, "x");
        var unusable = Path.Combine(blocker, "logs"); // unterhalb einer Datei: geht auch als root nicht

        var used = LogSetup.Init(unusable);

        Assert.NotNull(used);
        Assert.NotEqual(unusable, used);
        Assert.StartsWith(Path.GetTempPath(), used);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Init_with_blank_path_does_not_throw(string blank)
    {
        var used = LogSetup.Init(blank);

        Assert.NotNull(used);
        Assert.StartsWith(Path.GetTempPath(), used);
    }
}
