namespace FalcoN.Toolkit.Models;

/// <summary>
/// A settings.json tartalma. Csak az alkalmazás saját beállításai — játékfájlokat nem tartalmaz.
/// </summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>"hu" vagy "en".</summary>
    public string Language { get; set; } = "hu";

    /// <summary>Kézzel megadott FiveM mappa. Null/üres = automatikus felismerés.</summary>
    public string? FiveMPathOverride { get; set; }

    /// <summary>Kézzel megadott GTA V mappa. Null/üres = automatikus felismerés.</summary>
    public string? GtaVPathOverride { get; set; }

    public bool ScanOnStartup { get; set; } = true;

    public OptimizationProfile ActiveProfile { get; set; } = OptimizationProfile.None;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}

public enum OptimizationProfile
{
    None,
    Balanced,
    Performance,
    Quality,
}
