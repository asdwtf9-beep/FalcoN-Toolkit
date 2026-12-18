namespace FalcoN.Toolkit.Models;

public enum DetectionSource
{
    NotFound,
    ManualOverride,
    DefaultLocation,
    Registry,
    CitizenFxIni,
    Steam,
    EpicGames,
    RockstarLauncher,
    RunningProcess,
}

/// <summary>
/// Egy játék / kliens telepítésének felismerési eredménye.
/// </summary>
/// <param name="OverrideRejected">Kézi útvonal volt megadva, de érvénytelen volt, ezért automatikus felismerés történt.</param>
public sealed record InstallationInfo(bool IsInstalled, string? Path, DetectionSource Source, bool OverrideRejected = false)
{
    public static InstallationInfo NotFound(bool overrideRejected = false)
        => new(false, null, DetectionSource.NotFound, overrideRejected);

    public static InstallationInfo Found(string path, DetectionSource source, bool overrideRejected = false)
        => new(true, path, source, overrideRejected);
}

public sealed record GameInstallationStatus(InstallationInfo FiveM, InstallationInfo GtaV)
{
    public static GameInstallationStatus Empty { get; } = new(InstallationInfo.NotFound(), InstallationInfo.NotFound());
}

public enum FiveMRunState
{
    Unknown,
    NotInstalled,
    NotRunning,
    Running,
}
