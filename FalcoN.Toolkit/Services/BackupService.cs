using System.Text.Json;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface IBackupService
{
    string BackupRoot { get; }

    /// <summary>A mentésre jelölt (létező) konfigurációs fájlok.</summary>
    IReadOnlyList<string> GetCandidateFiles(GameInstallationStatus? games);

    Task<BackupResult> CreateBackupAsync(IReadOnlyCollection<string> files, BackupKind kind = BackupKind.Manual, string? note = null, CancellationToken ct = default);

    Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken ct = default);

    /// <summary>
    /// Visszaállítás. Előtte a jelenlegi fájlokról automatikusan biztonsági mentés készül.
    /// A felhasználói megerősítést a hívó (UI) kéri be.
    /// </summary>
    Task<RestoreResult> RestoreAsync(string backupId, CancellationToken ct = default);
}

/// <summary>
/// Konfigurációs fájlok biztonsági mentése és visszaállítása. Csak másol — soha nem töröl játékfájlt.
/// </summary>
public sealed class BackupService : IBackupService
{
    private const string ManifestFileName = "manifest.json";
    private const string FilesFolder = "files";

    private readonly GamePathEnvironment _env;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BackupService(string backupRoot, GamePathEnvironment env)
    {
        BackupRoot = backupRoot;
        _env = env;
    }

    public string BackupRoot { get; }

    public IReadOnlyList<string> GetCandidateFiles(GameInstallationStatus? games)
    {
        var candidates = new List<string>
        {
            Path.Combine(_env.RoamingAppData, "CitizenFX", "fivem.cfg"),
            Path.Combine(_env.RoamingAppData, "CitizenFX", "gta5_settings.xml"),
            Path.Combine(_env.Documents, "Rockstar Games", "GTA V", "settings.xml"),
        };

        if (games?.FiveM is { IsInstalled: true, Path: { } fiveMPath })
        {
            candidates.Add(Path.Combine(fiveMPath, "FiveM.app", "CitizenFX.ini"));
        }

        return candidates
            .Where(SafeFileExists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<BackupResult> CreateBackupAsync(IReadOnlyCollection<string> files, BackupKind kind = BackupKind.Manual, string? note = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
        {
            return BackupResult.Fail("No files to back up.");
        }

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await CreateBackupCoreAsync(files, kind, note, ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken ct = default)
    {
        if (!Directory.Exists(BackupRoot))
        {
            return [];
        }

        var result = new List<BackupInfo>();
        foreach (var dir in Directory.EnumerateDirectories(BackupRoot))
        {
            ct.ThrowIfCancellationRequested();
            var manifest = await TryReadManifestAsync(dir, ct).ConfigureAwait(false);
            if (manifest is not null)
            {
                result.Add(ToInfo(manifest, dir));
            }
        }

        return result.OrderByDescending(b => b.CreatedAt).ToList();
    }

    public async Task<RestoreResult> RestoreAsync(string backupId, CancellationToken ct = default)
    {
        ValidateBackupId(backupId);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var dir = Path.Combine(BackupRoot, backupId);
            var manifest = await TryReadManifestAsync(dir, ct).ConfigureAwait(false)
                           ?? throw new InvalidOperationException($"Backup '{backupId}' not found or manifest is invalid.");

            var dirFull = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
            var plan = new List<(string Source, string Target)>();
            var errors = new List<string>();
            foreach (var entry in manifest.Entries)
            {
                var source = Path.GetFullPath(Path.Combine(dir, entry.RelativeBackupPath));
                if (!source.StartsWith(dirFull, StringComparison.OrdinalIgnoreCase) || !Path.IsPathFullyQualified(entry.OriginalPath))
                {
                    errors.Add($"Invalid manifest entry skipped: {entry.OriginalPath}");
                    Log.Warning("Invalid manifest entry skipped in {Backup}: {Entry}", backupId, entry.OriginalPath);
                    continue;
                }

                if (!File.Exists(source))
                {
                    errors.Add($"Missing backup file: {entry.RelativeBackupPath}");
                    continue;
                }

                plan.Add((source, entry.OriginalPath));
            }

            if (plan.Count == 0)
            {
                return new RestoreResult(false, 0, null, errors.Count > 0 ? errors : ["Backup contains no restorable files."]);
            }

            // Biztonsági mentés a jelenlegi állapotról, mielőtt bármit felülírnánk.
            string? safetyId = null;
            var existingTargets = plan.Select(p => p.Target).Where(SafeFileExists).ToList();
            if (existingTargets.Count > 0)
            {
                var safety = await CreateBackupCoreAsync(existingTargets, BackupKind.PreRestore, backupId, ct).ConfigureAwait(false);
                if (!safety.Success)
                {
                    // Mentés nélkül nem írunk felül semmit.
                    return new RestoreResult(false, 0, null, [$"Safety backup failed: {safety.Error}"]);
                }

                safetyId = safety.Backup!.Id;
            }

            var restored = 0;
            foreach (var (source, target) in plan)
            {
                try
                {
                    var targetDir = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    await CopyFileAsync(source, target, ct).ConfigureAwait(false);
                    restored++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Log.Error(ex, "Restore failed for {Target}", target);
                    errors.Add($"{target}: {ex.Message}");
                }
            }

            Log.Information("Restored {Count} file(s) from backup {Backup} (safety backup: {Safety})", restored, backupId, safetyId);
            return new RestoreResult(errors.Count == 0, restored, safetyId, errors);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<BackupResult> CreateBackupCoreAsync(IReadOnlyCollection<string> files, BackupKind kind, string? note, CancellationToken ct)
    {
        string? backupDir = null;
        try
        {
            var (id, dir) = AllocateBackupDirectory();
            backupDir = dir;
            var filesDir = Path.Combine(dir, FilesFolder);
            Directory.CreateDirectory(filesDir);

            var manifest = new BackupManifest
            {
                Id = id,
                CreatedAt = DateTimeOffset.Now,
                Kind = kind,
                Note = note,
                AppVersion = AppInfo.Version,
            };

            var index = 0;
            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();
                var fullPath = Path.GetFullPath(file);
                var fileName = $"{index:D2}_{Path.GetFileName(fullPath)}";
                var target = Path.Combine(filesDir, fileName);
                await CopyFileAsync(fullPath, target, ct).ConfigureAwait(false);
                manifest.Entries.Add(new BackupEntry
                {
                    OriginalPath = fullPath,
                    RelativeBackupPath = Path.Combine(FilesFolder, fileName),
                    SizeBytes = new FileInfo(target).Length,
                });
                index++;
            }

            await using (var stream = new FileStream(Path.Combine(dir, ManifestFileName), FileMode.CreateNew, FileAccess.Write))
            {
                await JsonSerializer.SerializeAsync(stream, manifest, SettingsService.JsonOptions, ct).ConfigureAwait(false);
            }

            Log.Information("Backup {Id} created ({Kind}) with {Count} file(s)", id, kind, manifest.Entries.Count);
            return BackupResult.Ok(ToInfo(manifest, dir));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or ArgumentException or NotSupportedException)
        {
            Log.Error(ex, "Backup failed");
            TryDeletePartialBackup(backupDir);
            if (ex is OperationCanceledException)
            {
                throw;
            }

            return BackupResult.Fail(ex.Message);
        }
    }

    private (string Id, string Directory) AllocateBackupDirectory()
    {
        Directory.CreateDirectory(BackupRoot);
        var baseId = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var id = attempt == 0 ? baseId : $"{baseId}-{attempt}";
            var dir = Path.Combine(BackupRoot, id);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                return (id, dir);
            }
        }

        throw new IOException("Could not allocate a unique backup directory.");
    }

    private static async Task CopyFileAsync(string source, string target, CancellationToken ct)
    {
        // FileShare.ReadWrite: a játék nyitva tarthatja a fájlt, olvasni ettől még tudjuk.
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, useAsync: true);
        await using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await input.CopyToAsync(output, ct).ConfigureAwait(false);
    }

    private static async Task<BackupManifest?> TryReadManifestAsync(string dir, CancellationToken ct)
    {
        var path = Path.Combine(dir, ManifestFileName);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return await JsonSerializer.DeserializeAsync<BackupManifest>(stream, SettingsService.JsonOptions, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Invalid backup manifest: {Path}", path);
            return null;
        }
    }

    private static BackupInfo ToInfo(BackupManifest manifest, string dir)
        => new(manifest.Id, manifest.CreatedAt, manifest.Kind, manifest.Entries.Count, manifest.Entries.Sum(e => e.SizeBytes), dir, manifest.Note);

    private void TryDeletePartialBackup(string? dir)
    {
        // Csak a saját, éppen létrehozott (félkész) mentésmappánkat töröljük.
        if (dir is null || !Path.GetFullPath(dir).StartsWith(Path.GetFullPath(BackupRoot), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Could not clean up partial backup {Dir}", dir);
        }
    }

    private static void ValidateBackupId(string backupId)
    {
        if (string.IsNullOrWhiteSpace(backupId) ||
            backupId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            backupId.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid backup id.", nameof(backupId));
        }
    }

    private static bool SafeFileExists(string path)
    {
        try
        {
            return File.Exists(path);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
