using FalcoN.Toolkit.Services;
using Microsoft.Win32;

namespace FalcoN.Toolkit.Tests;

/// <summary>Ideiglenes mappa, amelyet a teszt végén töröl.</summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "falcon-tests", Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public string CreateFile(string relativePath, string content = "x")
    {
        var full = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>Memóriában tárolt registry a felismerési tesztekhez (a nézetet figyelmen kívül hagyja).</summary>
public sealed class FakeRegistryReader : IRegistryReader
{
    private readonly Dictionary<string, Dictionary<string, object>> _keys = new(StringComparer.OrdinalIgnoreCase);

    public FakeRegistryReader Set(RegistryHive hive, string subKey, string valueName, object value)
    {
        var key = $"{hive}\\{subKey}";
        if (!_keys.TryGetValue(key, out var values))
        {
            values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            _keys[key] = values;
        }

        values[valueName] = value;
        return this;
    }

    public object? GetValue(RegistryHive hive, string subKey, string valueName, RegistryView view = RegistryView.Default)
        => _keys.TryGetValue($"{hive}\\{subKey}", out var values) && values.TryGetValue(valueName, out var v) ? v : null;

    public IReadOnlyList<string> GetSubKeyNames(RegistryHive hive, string subKey, RegistryView view = RegistryView.Default)
    {
        var prefix = $"{hive}\\{subKey}\\";
        return _keys.Keys
            .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(k => k[prefix.Length..].Split('\\')[0])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
