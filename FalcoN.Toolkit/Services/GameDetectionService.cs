using FalcoN.Toolkit.Models;
using Microsoft.Win32;
using Serilog;

namespace FalcoN.Toolkit.Services;

/// <summary>
/// Rendszermappák, amelyekben a felismerés keres. Tesztekben felülírható.
/// </summary>
public sealed record GamePathEnvironment(string LocalAppData, string RoamingAppData, string ProgramData, string Documents, string Desktop = "")
{
    public static GamePathEnvironment CreateDefault() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
}

public interface IGameDetectionService
{
    InstallationInfo DetectFiveM(string? manualOverride);

    InstallationInfo DetectGtaV(string? manualOverride, InstallationInfo? fiveM = null);

    Task<GameInstallationStatus> DetectAllAsync(AppSettings settings, CancellationToken ct = default);

    bool IsValidFiveMDirectory(string? path);

    bool IsValidGtaVDirectory(string? path);
}

/// <summary>
/// FiveM és GTA V telepítési útvonalak felismerése. Csak olvas (fájlrendszer, registry), semmit nem módosít.
/// </summary>
public sealed class GameDetectionService : IGameDetectionService
{
    internal const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    internal const string RockstarGtaKey = @"SOFTWARE\Rockstar Games\Grand Theft Auto V";
    internal const string RockstarGtaVKey = @"SOFTWARE\Rockstar Games\GTAV";
    internal const string SteamKey = @"Software\Valve\Steam";

    private static readonly string[] GtaExecutables = ["GTA5.exe", "PlayGTAV.exe", "GTA5_Enhanced.exe"];

    // A FiveM a "Legacy" kiadással kompatibilis, ezért ezt keressük előbb.
    private static readonly string[] SteamGtaFolders = ["Grand Theft Auto V", "Grand Theft Auto V Legacy", "Grand Theft Auto V Enhanced"];

    private readonly IRegistryReader _registry;
    private readonly GamePathEnvironment _env;
    private readonly Func<string?> _runningFiveMDirectory;

    /// <param name="runningFiveMDirectory">A futó FiveM.exe mappáját adja vissza (vagy null). Tesztekben helyettesíthető.</param>
    public GameDetectionService(IRegistryReader registry, GamePathEnvironment env, Func<string?>? runningFiveMDirectory = null)
    {
        _registry = registry;
        _env = env;
        _runningFiveMDirectory = runningFiveMDirectory ?? (() => null);
    }

    public Task<GameInstallationStatus> DetectAllAsync(AppSettings settings, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Task.Run(
            () =>
            {
                var fiveM = DetectFiveM(settings.FiveMPathOverride);
                ct.ThrowIfCancellationRequested();
                var gta = DetectGtaV(settings.GtaVPathOverride, fiveM);
                Log.Information("Detection result: FiveM={FiveM} ({FiveMSource}), GTA V={Gta} ({GtaSource})", fiveM.Path, fiveM.Source, gta.Path, gta.Source);
                return new GameInstallationStatus(fiveM, gta);
            },
            ct);
    }

    public bool IsValidFiveMDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !SafeDirectoryExists(path))
        {
            return false;
        }

        return File.Exists(Path.Combine(path, "FiveM.exe")) || Directory.Exists(Path.Combine(path, "FiveM.app"));
    }

    public bool IsValidGtaVDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !SafeDirectoryExists(path))
        {
            return false;
        }

        return GtaExecutables.Any(exe => File.Exists(Path.Combine(path, exe)));
    }

    public InstallationInfo DetectFiveM(string? manualOverride)
    {
        var overrideRejected = false;
        if (!string.IsNullOrWhiteSpace(manualOverride))
        {
            if (IsValidFiveMDirectory(manualOverride))
            {
                return InstallationInfo.Found(Path.GetFullPath(manualOverride), DetectionSource.ManualOverride);
            }

            Log.Warning("Manual FiveM path is invalid: {Path}", manualOverride);
            overrideRejected = true;
        }

        try
        {
            // 1) Alapértelmezett telepítési hely (%LOCALAPPDATA%\FiveM), majd gyakori "hordozható" helyek
            foreach (var root in new[] { _env.LocalAppData, _env.Desktop, _env.Documents })
            {
                if (string.IsNullOrWhiteSpace(root))
                {
                    continue;
                }

                var candidate = Path.Combine(root, "FiveM");
                if (IsValidFiveMDirectory(candidate))
                {
                    return InstallationInfo.Found(candidate, DetectionSource.DefaultLocation, overrideRejected);
                }
            }

            // 2) Éppen futó FiveM.exe helye
            var running = _runningFiveMDirectory();
            if (IsValidFiveMDirectory(running))
            {
                return InstallationInfo.Found(running!, DetectionSource.RunningProcess, overrideRejected);
            }

            // 3) Windows "Programok és szolgáltatások" bejegyzések
            foreach (var candidate in FindUninstallLocations(RegistryHive.CurrentUser, "FiveM")
                         .Concat(FindUninstallLocations(RegistryHive.LocalMachine, "FiveM")))
            {
                if (IsValidFiveMDirectory(candidate))
                {
                    return InstallationInfo.Found(candidate, DetectionSource.Registry, overrideRejected);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "FiveM detection failed");
        }

        return InstallationInfo.NotFound(overrideRejected);
    }

    public InstallationInfo DetectGtaV(string? manualOverride, InstallationInfo? fiveM = null)
    {
        var overrideRejected = false;
        if (!string.IsNullOrWhiteSpace(manualOverride))
        {
            if (IsValidGtaVDirectory(manualOverride))
            {
                return InstallationInfo.Found(Path.GetFullPath(manualOverride), DetectionSource.ManualOverride);
            }

            Log.Warning("Manual GTA V path is invalid: {Path}", manualOverride);
            overrideRejected = true;
        }

        try
        {
            foreach (var (candidate, source) in EnumerateGtaCandidates(fiveM))
            {
                var resolved = ResolveGtaDirectory(candidate);
                if (resolved is not null)
                {
                    return InstallationInfo.Found(resolved, source, overrideRejected);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "GTA V detection failed");
        }

        return InstallationInfo.NotFound(overrideRejected);
    }

    private IEnumerable<(string Path, DetectionSource Source)> EnumerateGtaCandidates(InstallationInfo? fiveM)
    {
        // 1) A FiveM saját beállítása (CitizenFX.ini → IVPath)
        if (fiveM is { IsInstalled: true, Path: not null })
        {
            var iniPath = Path.Combine(fiveM.Path, "FiveM.app", "CitizenFX.ini");
            var fromIni = TryReadFile(iniPath) is { } ini ? CitizenFxIniParser.ReadGtaPath(ini) : null;
            if (fromIni is not null)
            {
                yield return (fromIni, DetectionSource.CitizenFxIni);
            }
        }

        // 2) Rockstar Games Launcher / Steam / Epic registry bejegyzések (32 és 64 bites nézet)
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            if (_registry.GetString(RegistryHive.LocalMachine, RockstarGtaKey, "InstallFolder", view) is { Length: > 0 } rockstar)
            {
                yield return (rockstar, DetectionSource.RockstarLauncher);
            }

            if (_registry.GetString(RegistryHive.LocalMachine, RockstarGtaVKey, "InstallFolderSteam", view) is { Length: > 0 } steamReg)
            {
                yield return (steamReg, DetectionSource.Steam);
            }

            if (_registry.GetString(RegistryHive.LocalMachine, RockstarGtaVKey, "InstallFolderEpic", view) is { Length: > 0 } epicReg)
            {
                yield return (epicReg, DetectionSource.EpicGames);
            }
        }

        // 3) Steam könyvtárak
        foreach (var steamPath in FindSteamGtaCandidates())
        {
            yield return (steamPath, DetectionSource.Steam);
        }

        // 4) Epic Games Launcher manifestek
        foreach (var epicPath in FindEpicGtaCandidates())
        {
            yield return (epicPath, DetectionSource.EpicGames);
        }

        // 5) Programok és szolgáltatások
        foreach (var candidate in FindUninstallLocations(RegistryHive.LocalMachine, "Grand Theft Auto V"))
        {
            yield return (candidate, DetectionSource.Registry);
        }
    }

    /// <summary>
    /// Néhány registry érték a játékmappa alkönyvtárára mutat (pl. "...\Grand Theft Auto V\GTAV"), ezért a szülőt is ellenőrizzük.
    /// </summary>
    private string? ResolveGtaDirectory(string candidate)
    {
        var trimmed = candidate.Trim().Trim('"').TrimEnd('\\', '/');
        if (trimmed.Length == 0)
        {
            return null;
        }

        if (IsValidGtaVDirectory(trimmed))
        {
            return trimmed;
        }

        var parent = SafeGetParent(trimmed);
        return parent is not null && IsValidGtaVDirectory(parent) ? parent : null;
    }

    private IEnumerable<string> FindSteamGtaCandidates()
    {
        var steamRoot = _registry.GetString(RegistryHive.CurrentUser, SteamKey, "SteamPath");
        if (string.IsNullOrWhiteSpace(steamRoot))
        {
            yield break;
        }

        steamRoot = steamRoot.Replace('/', '\\');
        var libraries = new List<string> { steamRoot };
        var vdf = TryReadFile(Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf"));
        if (vdf is not null)
        {
            libraries.AddRange(SteamLibraryParser.ReadLibraryPaths(vdf));
        }

        foreach (var library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var folder in SteamGtaFolders)
            {
                yield return Path.Combine(library, "steamapps", "common", folder);
            }
        }
    }

    private IEnumerable<string> FindEpicGtaCandidates()
    {
        var manifestDir = Path.Combine(_env.ProgramData, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!SafeDirectoryExists(manifestDir))
        {
            yield break;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(manifestDir, "*.item");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Debug(ex, "Epic manifests not readable");
            yield break;
        }

        foreach (var file in files)
        {
            var content = TryReadFile(file);
            if (content is null)
            {
                continue;
            }

            var (name, location) = EpicManifestParser.Read(content);
            if (name is not null && location is not null &&
                name.Contains("Grand Theft Auto V", StringComparison.OrdinalIgnoreCase))
            {
                yield return location;
            }
        }
    }

    private IEnumerable<string> FindUninstallLocations(RegistryHive hive, string displayNameContains)
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            foreach (var sub in _registry.GetSubKeyNames(hive, UninstallKey, view))
            {
                var keyPath = UninstallKey + "\\" + sub;
                var displayName = _registry.GetString(hive, keyPath, "DisplayName", view);
                if (displayName is null || !displayName.Contains(displayNameContains, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (_registry.GetString(hive, keyPath, "InstallLocation", view) is { Length: > 0 } location)
                {
                    yield return location.Trim().Trim('"');
                }

                if (_registry.GetString(hive, keyPath, "DisplayIcon", view) is { Length: > 0 } icon)
                {
                    var iconPath = icon.Split(',')[0].Trim().Trim('"');
                    var dir = SafeGetParent(iconPath);
                    if (dir is not null)
                    {
                        yield return dir;
                    }
                }
            }
        }
    }

    private static string? TryReadFile(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Debug(ex, "Could not read {Path}", path);
            return null;
        }
    }

    private static bool SafeDirectoryExists(string path)
    {
        try
        {
            return Directory.Exists(path);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    private static string? SafeGetParent(string path)
    {
        try
        {
            return Path.GetDirectoryName(path);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
