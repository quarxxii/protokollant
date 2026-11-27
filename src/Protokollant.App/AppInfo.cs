using System.Reflection;

namespace Protokollant.App;

internal static class AppInfo
{
    /// <summary>Anzeigeversion, z. B. „0.1.0“ (ohne den Git-Hash nach „+“).</summary>
    public static string Version { get; } = Resolve();

    private static string Resolve()
    {
        var info = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(info))
        {
            return "unbekannt";
        }

        var plus = info.IndexOf('+', StringComparison.Ordinal);
        return plus >= 0 ? info[..plus] : info;
    }
}
