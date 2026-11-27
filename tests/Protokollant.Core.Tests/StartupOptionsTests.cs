using Protokollant.Core.Startup;

namespace Protokollant.Core.Tests;

public class StartupOptionsTests
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(1500);

    [Fact]
    public void No_args_is_not_smoke()
    {
        var options = StartupOptions.Parse([]);

        Assert.False(options.IsSmoke);
        Assert.Null(options.SmokeScreenshotPath);
        Assert.Equal(DefaultDelay, options.SmokeDelay);
    }

    [Fact]
    public void Screenshot_path_is_parsed_including_spaces()
    {
        var options = StartupOptions.Parse(["--smoke-screenshot", @"C:\Temp\Mein Ordner\smoke.png"]);

        Assert.True(options.IsSmoke);
        Assert.Equal(@"C:\Temp\Mein Ordner\smoke.png", options.SmokeScreenshotPath);
    }

    [Fact]
    public void Missing_value_is_ignored()
    {
        var options = StartupOptions.Parse(["--smoke-screenshot"]);

        Assert.False(options.IsSmoke);
    }

    [Fact]
    public void Flag_followed_by_another_flag_does_not_swallow_it()
    {
        var options = StartupOptions.Parse(["--smoke-screenshot", "--smoke-delay-ms", "100"]);

        Assert.False(options.IsSmoke);
        Assert.Equal(TimeSpan.FromMilliseconds(100), options.SmokeDelay);
    }

    [Fact]
    public void Unknown_args_are_ignored()
    {
        var options = StartupOptions.Parse(["--foo", "bar", "--smoke-screenshot", "a.png", "-x"]);

        Assert.Equal("a.png", options.SmokeScreenshotPath);
    }

    [Fact]
    public void Flags_are_case_insensitive()
    {
        var options = StartupOptions.Parse(["--SMOKE-Screenshot", "a.png", "--Smoke-Delay-MS", "250"]);

        Assert.Equal("a.png", options.SmokeScreenshotPath);
        Assert.Equal(TimeSpan.FromMilliseconds(250), options.SmokeDelay);
    }

    [Theory]
    [InlineData("1000", 1000)]
    [InlineData("0", 0)]
    [InlineData("70000", 60000)] // zu groß: auf 60 s begrenzt
    [InlineData("-5", 0)]        // negativ: auf 0 begrenzt
    [InlineData("abc", 1500)]    // ungültig: Standard
    [InlineData("", 1500)]
    public void Delay_is_parsed_and_clamped(string value, int expectedMs)
    {
        var options = StartupOptions.Parse(["--smoke-delay-ms", value]);

        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), options.SmokeDelay);
    }
}
