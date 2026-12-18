using System.Text.Json;
using System.Text.RegularExpressions;

namespace FalcoN.Toolkit.Services;

/// <summary>
/// FiveM CitizenFX.ini olvasó. A [Game] szekció IVPath kulcsa a GTA V mappáját tartalmazza.
/// </summary>
public static class CitizenFxIniParser
{
    public static string? ReadGtaPath(string iniContent)
    {
        if (string.IsNullOrEmpty(iniContent))
        {
            return null;
        }

        foreach (var rawLine in iniContent.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#') || line.StartsWith('['))
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            if (key.Equals("IVPath", StringComparison.OrdinalIgnoreCase))
            {
                var value = line[(separator + 1)..].Trim().Trim('"');
                return value.Length == 0 ? null : value;
            }
        }

        return null;
    }
}

/// <summary>
/// Steam libraryfolders.vdf olvasó: visszaadja a Steam könyvtárak gyökérmappáit.
/// </summary>
public static partial class SteamLibraryParser
{
    [GeneratedRegex("\"path\"\\s+\"(?<path>[^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex PathRegex();

    public static IReadOnlyList<string> ReadLibraryPaths(string vdfContent)
    {
        if (string.IsNullOrEmpty(vdfContent))
        {
            return [];
        }

        return PathRegex()
            .Matches(vdfContent)
            .Select(m => m.Groups["path"].Value.Replace(@"\\", @"\"))
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

/// <summary>
/// Epic Games Launcher manifest (*.item) olvasó.
/// </summary>
public static class EpicManifestParser
{
    public static (string? DisplayName, string? InstallLocation) Read(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var name = root.TryGetProperty("DisplayName", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            var location = root.TryGetProperty("InstallLocation", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
            return (name, location);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }
}
