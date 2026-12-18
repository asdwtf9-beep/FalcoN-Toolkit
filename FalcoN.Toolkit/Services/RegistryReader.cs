using System.Security;
using Microsoft.Win32;
using Serilog;

namespace FalcoN.Toolkit.Services;

/// <summary>
/// Csak olvasó registry hozzáférés (tesztelhetőség miatt interfész mögött).
/// </summary>
public interface IRegistryReader
{
    object? GetValue(RegistryHive hive, string subKey, string valueName, RegistryView view = RegistryView.Default);

    IReadOnlyList<string> GetSubKeyNames(RegistryHive hive, string subKey, RegistryView view = RegistryView.Default);
}

public static class RegistryReaderExtensions
{
    public static string? GetString(this IRegistryReader reader, RegistryHive hive, string subKey, string valueName, RegistryView view = RegistryView.Default)
        => reader.GetValue(hive, subKey, valueName, view) as string;
}

public sealed class WindowsRegistryReader : IRegistryReader
{
    public object? GetValue(RegistryHive hive, string subKey, string valueName, RegistryView view = RegistryView.Default)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = baseKey.OpenSubKey(subKey, writable: false);
            return key?.GetValue(valueName);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            Log.Debug(ex, "Registry read failed: {Hive}\\{SubKey}:{Value}", hive, subKey, valueName);
            return null;
        }
    }

    public IReadOnlyList<string> GetSubKeyNames(RegistryHive hive, string subKey, RegistryView view = RegistryView.Default)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = baseKey.OpenSubKey(subKey, writable: false);
            return key?.GetSubKeyNames() ?? [];
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            Log.Debug(ex, "Registry enumerate failed: {Hive}\\{SubKey}", hive, subKey);
            return [];
        }
    }
}
