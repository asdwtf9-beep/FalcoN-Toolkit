using System.ComponentModel;
using System.Windows.Input;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;

namespace FalcoN.Toolkit.ViewModels;

public sealed record GpuDisplay(string Name, string MemoryText, string? DriverText);

/// <summary>
/// Dashboard: valós hardver- és telepítési adatok, gyorsműveletek.
/// </summary>
public sealed class DashboardViewModel : PageViewModelBase
{
    private readonly AppState _state;
    private readonly ISettingsService _settings;
    private readonly IShellService _shell;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _loc;

    public DashboardViewModel(
        AppState state,
        ISettingsService settings,
        ISystemScanService scan,
        IBackupWorkflowService backupWorkflow,
        IShellService shell,
        INotificationService notifications,
        ILocalizationService loc)
    {
        _state = state;
        _settings = settings;
        _shell = shell;
        _notifications = notifications;
        _loc = loc;

        ScanCommand = new AsyncRelayCommand(ct => scan.ScanAsync(ct), () => !_state.IsScanning);
        CreateBackupCommand = new AsyncRelayCommand(ct => backupWorkflow.CreateManualBackupAsync(ct), () => !_state.IsScanning);
        OpenFiveMFolderCommand = new RelayCommand(() => OpenFolder(_state.Games.FiveM.Path), () => FiveMInstalled);
        OpenGtaFolderCommand = new RelayCommand(() => OpenFolder(_state.Games.GtaV.Path), () => GtaInstalled);

        _state.PropertyChanged += OnStateChanged;
        _settings.SettingsChanged += (_, _) => Refresh();
        _loc.LanguageChanged += (_, _) => Refresh();
    }

    public override PageKey Page => PageKey.Dashboard;

    public AsyncRelayCommand ScanCommand { get; }

    public AsyncRelayCommand CreateBackupCommand { get; }

    public ICommand OpenFiveMFolderCommand { get; }

    public ICommand OpenGtaFolderCommand { get; }

    public bool IsScanning => _state.IsScanning;

    public bool HasScanned => _state.HasScanned;

    public string LastScanText => _state.LastScan is { } t
        ? _loc.Format("Dashboard.LastScan", t.LocalDateTime.ToString("g"))
        : _loc.Get("Common.NotScanned");

    // --- Játékok ---
    public bool FiveMInstalled => _state.Games.FiveM.IsInstalled;

    public string FiveMStatusText => DisplayText.InstallStatus(_loc, _state, _state.Games.FiveM);

    public string FiveMPath => _state.Games.FiveM.Path ?? DisplayText.Placeholder;

    public string FiveMSourceText => DisplayText.Source(_loc, _state.Games.FiveM.Source);

    public bool GtaInstalled => _state.Games.GtaV.IsInstalled;

    public string GtaStatusText => DisplayText.InstallStatus(_loc, _state, _state.Games.GtaV);

    public string GtaPath => _state.Games.GtaV.Path ?? DisplayText.Placeholder;

    public string GtaSourceText => DisplayText.Source(_loc, _state.Games.GtaV.Source);

    // --- Hardver ---
    public string CpuName => _state.Hardware?.Cpu?.Name ?? PlaceholderOrUnavailable;

    public string CpuDetails => _state.Hardware?.Cpu is { } cpu
        ? _loc.Format("Dashboard.CpuDetails", cpu.Cores, cpu.LogicalProcessors, cpu.MaxClockMhz)
        : string.Empty;

    public IReadOnlyList<GpuDisplay> Gpus => _state.Hardware?.Gpus
        .Select(g => new GpuDisplay(
            g.Name,
            _loc.Format("Dashboard.Vram", g.DedicatedMemoryBytes is { } m ? ByteSizeFormatter.Format(m, 0) : _loc.Get("Common.NotAvailable")),
            string.IsNullOrWhiteSpace(g.DriverVersion) ? null : _loc.Format("Dashboard.Driver", g.DriverVersion)))
        .ToList() ?? [];

    public bool HasGpus => Gpus.Count > 0;

    public string GpuPlaceholder => PlaceholderOrUnavailable;

    public string RamText => _state.Hardware is { TotalMemoryBytes: > 0 } hw
        ? ByteSizeFormatter.Format(hw.TotalMemoryBytes, 0)
        : PlaceholderOrUnavailable;

    public string OsName => _state.Hardware?.Os?.Name ?? PlaceholderOrUnavailable;

    public string OsDetails => _state.Hardware?.Os is { } os
        ? _loc.Format("Dashboard.OsDetails", os.DisplayVersion ?? DisplayText.Placeholder, os.Build, os.Architecture)
        : string.Empty;

    public string ProfileText => _loc.Get($"Profile.{_settings.Current.ActiveProfile}");

    private string PlaceholderOrUnavailable => _state.HasScanned ? _loc.Get("Common.NotAvailable") : DisplayText.Placeholder;

    private void OpenFolder(string? path)
    {
        if (!_shell.OpenFolder(path))
        {
            _notifications.Notify(_loc.Format("Notify.FolderNotFound", path ?? DisplayText.Placeholder), NotificationLevel.Warning);
        }
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        // Üres név: minden kötés frissül.
        OnPropertyChanged(string.Empty);
        CommandManager.InvalidateRequerySuggested();
    }
}
