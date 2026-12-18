using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;

namespace FalcoN.Toolkit.Tests;

public sealed class BackupServiceTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private BackupService CreateService() => new(
        _temp.Combine("Backups"),
        new GamePathEnvironment(_temp.Combine("Local"), _temp.Combine("Roaming"), _temp.Combine("PD"), _temp.Combine("Docs")));

    [Fact]
    public void Candidate_files_only_include_existing_files()
    {
        _temp.CreateFile(@"Roaming\CitizenFX\fivem.cfg");
        _temp.CreateFile(@"Docs\Rockstar Games\GTA V\settings.xml");
        _temp.CreateFile(@"FiveM\FiveM.app\CitizenFX.ini");
        var games = new GameInstallationStatus(InstallationInfo.Found(_temp.Combine("FiveM"), DetectionSource.ManualOverride), InstallationInfo.NotFound());

        var files = CreateService().GetCandidateFiles(games);

        Assert.Equal(3, files.Count);
        Assert.DoesNotContain(files, f => f.EndsWith("gta5_settings.xml", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Empty_file_list_fails_without_creating_backup()
    {
        var service = CreateService();

        var result = await service.CreateBackupAsync([]);

        Assert.False(result.Success);
        Assert.Empty(await service.ListBackupsAsync());
    }

    [Fact]
    public async Task Backup_copies_files_and_writes_manifest()
    {
        var file = _temp.CreateFile(@"Roaming\CitizenFX\fivem.cfg", "seta x 1");
        var service = CreateService();

        var result = await service.CreateBackupAsync([file]);

        Assert.True(result.Success);
        Assert.Equal(1, result.Backup!.FileCount);
        Assert.True(File.Exists(Path.Combine(result.Backup.Directory, "manifest.json")));
        var list = await service.ListBackupsAsync();
        Assert.Single(list);
        Assert.Equal(BackupKind.Manual, list[0].Kind);
        // Az eredeti fájl érintetlen.
        Assert.Equal("seta x 1", File.ReadAllText(file));
    }

    [Fact]
    public async Task Restore_brings_back_content_and_creates_safety_backup_first()
    {
        var file = _temp.CreateFile(@"Docs\Rockstar Games\GTA V\settings.xml", "original");
        var service = CreateService();
        var backup = await service.CreateBackupAsync([file]);
        File.WriteAllText(file, "modified");

        var restore = await service.RestoreAsync(backup.Backup!.Id);

        Assert.True(restore.Success);
        Assert.Equal(1, restore.RestoredFiles);
        Assert.Equal("original", File.ReadAllText(file));
        Assert.NotNull(restore.SafetyBackupId);

        var all = await service.ListBackupsAsync();
        var safety = Assert.Single(all, b => b.Kind == BackupKind.PreRestore);
        var safetyFile = Directory.GetFiles(Path.Combine(safety.Directory, "files")).Single();
        Assert.Equal("modified", File.ReadAllText(safetyFile));
    }

    [Fact]
    public async Task Restore_recreates_deleted_file()
    {
        var file = _temp.CreateFile(@"Roaming\CitizenFX\fivem.cfg", "cfg");
        var service = CreateService();
        var backup = await service.CreateBackupAsync([file]);
        File.Delete(file);

        var restore = await service.RestoreAsync(backup.Backup!.Id);

        Assert.True(restore.Success);
        Assert.Null(restore.SafetyBackupId); // nem volt mit menteni
        Assert.Equal("cfg", File.ReadAllText(file));
    }

    [Theory]
    [InlineData("..\\evil")]
    [InlineData("a/b")]
    [InlineData("")]
    public async Task Restore_rejects_invalid_backup_ids(string id)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => CreateService().RestoreAsync(id));
    }

    [Fact]
    public async Task Restore_skips_manifest_entries_pointing_outside_backup()
    {
        var file = _temp.CreateFile(@"Roaming\CitizenFX\fivem.cfg", "cfg");
        var service = CreateService();
        var backup = await service.CreateBackupAsync([file]);
        var manifestPath = Path.Combine(backup.Backup!.Directory, "manifest.json");
        File.WriteAllText(manifestPath, File.ReadAllText(manifestPath).Replace("files\\\\00_fivem.cfg", "..\\\\..\\\\outside.txt"));

        var restore = await service.RestoreAsync(backup.Backup.Id);

        Assert.False(restore.Success);
        Assert.Equal(0, restore.RestoredFiles);
    }

    [Fact]
    public async Task Corrupt_manifest_is_ignored_when_listing()
    {
        Directory.CreateDirectory(_temp.Combine("Backups", "broken"));
        File.WriteAllText(_temp.Combine("Backups", "broken", "manifest.json"), "{ not json");

        var list = await CreateService().ListBackupsAsync();

        Assert.Empty(list);
    }
}
