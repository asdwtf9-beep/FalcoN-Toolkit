using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;

namespace FalcoN.Toolkit.ViewModels;

/// <summary>
/// Közös megjelenítési szövegek (lokalizált).
/// </summary>
internal static class DisplayText
{
    public const string Placeholder = "—";

    public static string Source(ILocalizationService loc, DetectionSource source) => loc.Get($"Source.{source}");

    public static string InstallStatus(ILocalizationService loc, AppState state, InstallationInfo info)
    {
        if (!state.HasScanned)
        {
            return loc.Get("Common.NotScanned");
        }

        return loc.Get(info.IsInstalled ? "Common.Installed" : "Common.NotFound");
    }

    public static string BackupKind(ILocalizationService loc, BackupKind kind) => loc.Get($"Backup.Kind.{kind}");
}
