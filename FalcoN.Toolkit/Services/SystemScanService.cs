using FalcoN.Toolkit.Models;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface ISystemScanService
{
    Task ScanAsync(CancellationToken ct = default);
}

/// <summary>
/// Hardver és játékútvonal felmérés összehangolása; az eredmény az <see cref="AppState"/>-be kerül.
/// </summary>
public sealed class SystemScanService : ISystemScanService
{
    private readonly IHardwareService _hardware;
    private readonly IGameDetectionService _games;
    private readonly ISettingsService _settings;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _loc;
    private readonly AppState _state;

    public SystemScanService(
        IHardwareService hardware,
        IGameDetectionService games,
        ISettingsService settings,
        INotificationService notifications,
        ILocalizationService loc,
        AppState state)
    {
        _hardware = hardware;
        _games = games;
        _settings = settings;
        _notifications = notifications;
        _loc = loc;
        _state = state;
    }

    public async Task ScanAsync(CancellationToken ct = default)
    {
        if (_state.IsScanning)
        {
            return;
        }

        _state.IsScanning = true;
        _notifications.SetStatus(_loc.Get("Status.Scanning"));
        Log.Information("System scan started");
        try
        {
            var hardwareTask = _hardware.DetectAsync(ct);
            var gamesTask = _games.DetectAllAsync(_settings.Current, ct);
            await Task.WhenAll(hardwareTask, gamesTask);

            _state.Hardware = hardwareTask.Result;
            _state.Games = gamesTask.Result;
            _state.LastScan = DateTimeOffset.Now;
            _state.HasScanned = true;

            ReportOverrideProblems(gamesTask.Result);
            if (hardwareTask.Result.Warnings.Count > 0)
            {
                _notifications.Notify(_loc.Format("Notify.HardwarePartial", string.Join(", ", hardwareTask.Result.Warnings)), NotificationLevel.Warning);
            }

            _notifications.Notify(_loc.Get("Notify.ScanCompleted"), NotificationLevel.Success);
            Log.Information("System scan completed");
        }
        catch (OperationCanceledException)
        {
            Log.Information("System scan cancelled");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "System scan failed");
            _notifications.Notify(_loc.Format("Notify.ScanFailed", ex.Message), NotificationLevel.Error);
        }
        finally
        {
            _state.IsScanning = false;
            _notifications.SetStatus(_loc.Get("Status.Ready"));
        }
    }

    private void ReportOverrideProblems(GameInstallationStatus games)
    {
        if (games.FiveM.OverrideRejected)
        {
            _notifications.Notify(_loc.Format("Notify.OverrideRejected", "FiveM"), NotificationLevel.Warning);
        }

        if (games.GtaV.OverrideRejected)
        {
            _notifications.Notify(_loc.Format("Notify.OverrideRejected", "GTA V"), NotificationLevel.Warning);
        }
    }
}
