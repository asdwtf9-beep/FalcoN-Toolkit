using FalcoN.Toolkit.Models;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface IBackupWorkflowService
{
    /// <summary>Kézi mentés a felismert konfigurációs fájlokról, értesítéssel.</summary>
    Task<BackupResult?> CreateManualBackupAsync(CancellationToken ct = default);

    /// <summary>Visszaállítás felhasználói megerősítés után. False, ha a felhasználó megszakította vagy hiba történt.</summary>
    Task<bool> RestoreWithConfirmationAsync(BackupInfo backup, CancellationToken ct = default);
}

/// <summary>
/// A mentés/visszaállítás felhasználói folyamata (megerősítés, állapotsor, értesítések).
/// </summary>
public sealed class BackupWorkflowService : IBackupWorkflowService
{
    private readonly IBackupService _backup;
    private readonly AppState _state;
    private readonly IDialogService _dialogs;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _loc;

    public BackupWorkflowService(IBackupService backup, AppState state, IDialogService dialogs, INotificationService notifications, ILocalizationService loc)
    {
        _backup = backup;
        _state = state;
        _dialogs = dialogs;
        _notifications = notifications;
        _loc = loc;
    }

    public async Task<BackupResult?> CreateManualBackupAsync(CancellationToken ct = default)
    {
        var files = _backup.GetCandidateFiles(_state.Games);
        if (files.Count == 0)
        {
            _notifications.Notify(_loc.Get("Notify.BackupNothing"), NotificationLevel.Warning);
            return null;
        }

        _notifications.SetStatus(_loc.Get("Status.BackupRunning"));
        try
        {
            var result = await _backup.CreateBackupAsync(files, BackupKind.Manual, null, ct);
            if (result.Success)
            {
                _notifications.Notify(_loc.Format("Notify.BackupCreated", result.Backup!.FileCount), NotificationLevel.Success);
            }
            else
            {
                _notifications.Notify(_loc.Format("Notify.BackupFailed", result.Error), NotificationLevel.Error);
            }

            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Manual backup failed");
            _notifications.Notify(_loc.Format("Notify.BackupFailed", ex.Message), NotificationLevel.Error);
            return null;
        }
        finally
        {
            _notifications.SetStatus(_loc.Get("Status.Ready"));
        }
    }

    public async Task<bool> RestoreWithConfirmationAsync(BackupInfo backup, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(backup);
        var confirmed = _dialogs.Confirm(
            _loc.Get("Config.RestoreConfirmTitle"),
            _loc.Format("Config.RestoreConfirmMessage", backup.CreatedAt.LocalDateTime.ToString("g"), backup.FileCount),
            _loc.Get("Config.Restore"),
            _loc.Get("Common.Cancel"));
        if (!confirmed)
        {
            return false;
        }

        _notifications.SetStatus(_loc.Get("Status.Restoring"));
        try
        {
            var result = await _backup.RestoreAsync(backup.Id, ct);
            if (result.Success)
            {
                _notifications.Notify(_loc.Format("Notify.RestoreCompleted", result.RestoredFiles, result.SafetyBackupId ?? "—"), NotificationLevel.Success);
                return true;
            }

            _notifications.Notify(_loc.Format("Notify.RestoreFailed", string.Join("; ", result.Errors)), NotificationLevel.Error);
            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Restore failed");
            _notifications.Notify(_loc.Format("Notify.RestoreFailed", ex.Message), NotificationLevel.Error);
            return false;
        }
        finally
        {
            _notifications.SetStatus(_loc.Get("Status.Ready"));
        }
    }
}
