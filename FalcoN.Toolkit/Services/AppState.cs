using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;

namespace FalcoN.Toolkit.Services;

/// <summary>
/// A modulok között megosztott, megfigyelhető alkalmazásállapot (felmérés eredménye).
/// </summary>
public sealed class AppState : ObservableObject
{
    private HardwareInfo? _hardware;
    private GameInstallationStatus _games = GameInstallationStatus.Empty;
    private bool _isScanning;
    private bool _hasScanned;
    private DateTimeOffset? _lastScan;

    public HardwareInfo? Hardware
    {
        get => _hardware;
        set => SetProperty(ref _hardware, value);
    }

    public GameInstallationStatus Games
    {
        get => _games;
        set => SetProperty(ref _games, value);
    }

    public bool IsScanning
    {
        get => _isScanning;
        set => SetProperty(ref _isScanning, value);
    }

    public bool HasScanned
    {
        get => _hasScanned;
        set => SetProperty(ref _hasScanned, value);
    }

    public DateTimeOffset? LastScan
    {
        get => _lastScan;
        set => SetProperty(ref _lastScan, value);
    }
}
