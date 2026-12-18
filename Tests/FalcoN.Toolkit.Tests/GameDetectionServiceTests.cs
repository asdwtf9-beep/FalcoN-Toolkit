using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;
using Microsoft.Win32;

namespace FalcoN.Toolkit.Tests;

public sealed class GameDetectionServiceTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    private GamePathEnvironment Env => new(
        _temp.Combine("Local"), _temp.Combine("Roaming"), _temp.Combine("ProgramData"), _temp.Combine("Documents"), _temp.Combine("Desktop"));

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Nothing_installed_returns_not_found()
    {
        var service = new GameDetectionService(new FakeRegistryReader(), Env);

        Assert.False(service.DetectFiveM(null).IsInstalled);
        Assert.False(service.DetectGtaV(null).IsInstalled);
    }

    [Fact]
    public void FiveM_in_default_localappdata_location_is_found()
    {
        _temp.CreateFile(@"Local\FiveM\FiveM.exe");
        var service = new GameDetectionService(new FakeRegistryReader(), Env);

        var result = service.DetectFiveM(null);

        Assert.True(result.IsInstalled);
        Assert.Equal(DetectionSource.DefaultLocation, result.Source);
        Assert.Equal(_temp.Combine("Local", "FiveM"), result.Path);
    }

    [Fact]
    public void FiveM_on_desktop_is_found()
    {
        Directory.CreateDirectory(_temp.Combine("Desktop", "FiveM", "FiveM.app"));
        var service = new GameDetectionService(new FakeRegistryReader(), Env);

        var result = service.DetectFiveM(null);

        Assert.True(result.IsInstalled);
        Assert.Equal(_temp.Combine("Desktop", "FiveM"), result.Path);
    }

    [Fact]
    public void FiveM_found_from_running_process_directory()
    {
        var custom = _temp.Combine("Games", "FiveM");
        _temp.CreateFile(@"Games\FiveM\FiveM.exe");
        var service = new GameDetectionService(new FakeRegistryReader(), Env, () => custom);

        var result = service.DetectFiveM(null);

        Assert.Equal(DetectionSource.RunningProcess, result.Source);
        Assert.Equal(custom, result.Path);
    }

    [Fact]
    public void Valid_manual_override_wins()
    {
        _temp.CreateFile(@"Local\FiveM\FiveM.exe");
        _temp.CreateFile(@"Custom\FiveM.exe");
        var service = new GameDetectionService(new FakeRegistryReader(), Env);

        var result = service.DetectFiveM(_temp.Combine("Custom"));

        Assert.Equal(DetectionSource.ManualOverride, result.Source);
        Assert.False(result.OverrideRejected);
    }

    [Fact]
    public void Invalid_manual_override_falls_back_and_is_flagged()
    {
        _temp.CreateFile(@"Local\FiveM\FiveM.exe");
        var service = new GameDetectionService(new FakeRegistryReader(), Env);

        var result = service.DetectFiveM(_temp.Combine("DoesNotExist"));

        Assert.True(result.IsInstalled);
        Assert.Equal(DetectionSource.DefaultLocation, result.Source);
        Assert.True(result.OverrideRejected);
    }

    [Fact]
    public void Gta_found_via_CitizenFx_ini()
    {
        _temp.CreateFile(@"Local\FiveM\FiveM.exe");
        var gtaDir = _temp.Combine("Games", "GTAV");
        _temp.CreateFile(@"Games\GTAV\GTA5.exe");
        _temp.CreateFile(@"Local\FiveM\FiveM.app\CitizenFX.ini", $"[Game]\r\nIVPath={gtaDir}\r\n");
        var service = new GameDetectionService(new FakeRegistryReader(), Env);

        var fiveM = service.DetectFiveM(null);
        var gta = service.DetectGtaV(null, fiveM);

        Assert.True(gta.IsInstalled);
        Assert.Equal(DetectionSource.CitizenFxIni, gta.Source);
        Assert.Equal(gtaDir, gta.Path);
    }

    [Fact]
    public void Gta_found_via_rockstar_registry()
    {
        var gtaDir = _temp.Combine("Rockstar", "Grand Theft Auto V");
        _temp.CreateFile(@"Rockstar\Grand Theft Auto V\PlayGTAV.exe");
        var registry = new FakeRegistryReader().Set(RegistryHive.LocalMachine, GameDetectionService.RockstarGtaKey, "InstallFolder", gtaDir);
        var service = new GameDetectionService(registry, Env);

        var gta = service.DetectGtaV(null);

        Assert.Equal(DetectionSource.RockstarLauncher, gta.Source);
        Assert.Equal(gtaDir, gta.Path);
    }

    [Fact]
    public void Gta_registry_value_pointing_to_subfolder_resolves_to_parent()
    {
        var gtaDir = _temp.Combine("Steam", "Grand Theft Auto V");
        _temp.CreateFile(@"Steam\Grand Theft Auto V\GTA5.exe");
        var registry = new FakeRegistryReader().Set(RegistryHive.LocalMachine, GameDetectionService.RockstarGtaVKey, "InstallFolderSteam", Path.Combine(gtaDir, "GTAV"));
        var service = new GameDetectionService(registry, Env);

        var gta = service.DetectGtaV(null);

        Assert.Equal(gtaDir, gta.Path);
        Assert.Equal(DetectionSource.Steam, gta.Source);
    }

    [Fact]
    public void Gta_found_in_secondary_steam_library()
    {
        var steamRoot = _temp.Combine("Steam");
        var library = _temp.Combine("SteamLib2");
        _temp.CreateFile(@"SteamLib2\steamapps\common\Grand Theft Auto V\GTA5.exe");
        _temp.CreateFile(@"Steam\steamapps\libraryfolders.vdf",
            "\"libraryfolders\"\n{\n \"0\" { \"path\" \"" + steamRoot.Replace(@"\", @"\\") + "\" }\n \"1\" { \"path\" \"" + library.Replace(@"\", @"\\") + "\" }\n}");
        var registry = new FakeRegistryReader().Set(RegistryHive.CurrentUser, GameDetectionService.SteamKey, "SteamPath", steamRoot.Replace('\\', '/'));
        var service = new GameDetectionService(registry, Env);

        var gta = service.DetectGtaV(null);

        Assert.Equal(DetectionSource.Steam, gta.Source);
        Assert.Equal(Path.Combine(library, "steamapps", "common", "Grand Theft Auto V"), gta.Path);
    }

    [Fact]
    public void Gta_found_via_epic_manifest()
    {
        var gtaDir = _temp.Combine("Epic", "GTAV");
        _temp.CreateFile(@"Epic\GTAV\GTA5.exe");
        _temp.CreateFile(@"ProgramData\Epic\EpicGamesLauncher\Data\Manifests\abc.item",
            "{\"DisplayName\":\"Grand Theft Auto V\",\"InstallLocation\":\"" + gtaDir.Replace(@"\", @"\\") + "\"}");
        var service = new GameDetectionService(new FakeRegistryReader(), Env);

        var gta = service.DetectGtaV(null);

        Assert.Equal(DetectionSource.EpicGames, gta.Source);
        Assert.Equal(gtaDir, gta.Path);
    }

    [Fact]
    public void FiveM_found_via_uninstall_registry_entry()
    {
        var dir = _temp.Combine("Apps", "FiveMx");
        _temp.CreateFile(@"Apps\FiveMx\FiveM.exe");
        var key = GameDetectionService.UninstallKey + @"\CitizenFX_FiveM";
        var registry = new FakeRegistryReader()
            .Set(RegistryHive.CurrentUser, key, "DisplayName", "FiveM")
            .Set(RegistryHive.CurrentUser, key, "InstallLocation", dir);
        var service = new GameDetectionService(registry, Env);

        var result = service.DetectFiveM(null);

        Assert.Equal(DetectionSource.Registry, result.Source);
        Assert.Equal(dir, result.Path);
    }

    [Fact]
    public async Task DetectAllAsync_uses_settings_overrides()
    {
        _temp.CreateFile(@"F\FiveM.exe");
        _temp.CreateFile(@"G\GTA5.exe");
        var service = new GameDetectionService(new FakeRegistryReader(), Env);
        var settings = new AppSettings { FiveMPathOverride = _temp.Combine("F"), GtaVPathOverride = _temp.Combine("G") };

        var status = await service.DetectAllAsync(settings);

        Assert.Equal(DetectionSource.ManualOverride, status.FiveM.Source);
        Assert.Equal(DetectionSource.ManualOverride, status.GtaV.Source);
    }
}
