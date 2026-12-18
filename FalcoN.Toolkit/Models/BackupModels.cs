namespace FalcoN.Toolkit.Models;

public enum BackupKind
{
    Manual,
    PreRestore,
}

public sealed class BackupEntry
{
    /// <summary>Az eredeti fájl teljes útvonala.</summary>
    public string OriginalPath { get; set; } = string.Empty;

    /// <summary>A mentett példány útvonala a mentés mappájához képest.</summary>
    public string RelativeBackupPath { get; set; } = string.Empty;

    public long SizeBytes { get; set; }
}

/// <summary>
/// A mentés mappájában tárolt manifest.json tartalma.
/// </summary>
public sealed class BackupManifest
{
    public int SchemaVersion { get; set; } = 1;

    public string Id { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public BackupKind Kind { get; set; } = BackupKind.Manual;

    public string? Note { get; set; }

    public string AppVersion { get; set; } = string.Empty;

    public List<BackupEntry> Entries { get; set; } = [];
}

public sealed record BackupInfo(string Id, DateTimeOffset CreatedAt, BackupKind Kind, int FileCount, long TotalBytes, string Directory, string? Note);

public sealed record BackupResult(bool Success, BackupInfo? Backup, string? Error)
{
    public static BackupResult Ok(BackupInfo info) => new(true, info, null);

    public static BackupResult Fail(string error) => new(false, null, error);
}

public sealed record RestoreResult(bool Success, int RestoredFiles, string? SafetyBackupId, IReadOnlyList<string> Errors);
