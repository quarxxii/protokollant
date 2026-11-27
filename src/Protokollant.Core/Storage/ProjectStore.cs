using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Protokollant.Core.Model;

namespace Protokollant.Core.Storage;

/// <summary>
/// Liest und schreibt <c>projekt.json</c>. Schreiben ist atomar (temp + Ersetzen, mit .bak):
/// ein Absturz mitten im Speichern lässt immer eine ganze Datei zurück.
/// </summary>
public static class ProjectStore
{
    public const string FileName = "projekt.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static void Save(ProtocolProject project, string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FileName);
        var temp = path + ".tmp";
        var backup = path + ".bak";

        File.WriteAllText(temp, JsonSerializer.Serialize(project, Options), new UTF8Encoding(false));
        if (File.Exists(path))
        {
            File.Replace(temp, path, backup);
        }
        else
        {
            File.Move(temp, path);
        }
    }

    /// <summary>Lädt das Projekt; ist die Hauptdatei beschädigt, wird die Sicherung (.bak) verwendet.</summary>
    public static ProtocolProject Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            return Read(path);
        }
        catch (Exception ex) when (ex is JsonException or IOException or FileNotFoundException)
        {
            var backup = path + ".bak";
            if (File.Exists(backup))
            {
                return Read(backup);
            }

            throw;
        }
    }

    private static ProtocolProject Read(string file) =>
        JsonSerializer.Deserialize<ProtocolProject>(File.ReadAllText(file, Encoding.UTF8), Options)
        ?? throw new JsonException($"Leere Projektdatei: {file}");
}
