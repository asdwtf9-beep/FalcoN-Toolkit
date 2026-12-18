using System.ComponentModel;
using System.Windows.Input;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;
using Serilog;

namespace FalcoN.Toolkit.ViewModels;

/// <summary>
/// Beállítások szerkesztése. A változások csak a Mentés gombra lépnek életbe.
/// </summary>
public sealed class SettingsViewModel : PageViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly IGameDetectionService _detection;
    private readonly ISystemScanService _scan;
    private readonly IDialogService _dialogs;
    private readonly IShellService _shell;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _loc;
    private readonly AppState _state;
    private readonly AppPaths _paths;

    private string _language = "hu";
    private string _fiveMPath = string.Empty;
    private string _gtaPath = string.Empty;
    private bool _scanOnStartup = true;

    public SettingsViewModel(
        ISettingsService settings,
        IGameDetectionService detection,
        ISystemScanService scan,
        IDialogService dialogs,
        IShellService shell,
        INotificationService notifications,
        ILocalizationService loc,
        AppState state,
        AppPaths paths)
    {
        _settings = settings;
        _detection = detection;
        _scan = scan;
        _dialogs = dialogs;
        _shell = shell;
        _notifications = notifications;
        _loc = loc;
        _state = state;
        _paths = paths;

        SaveCommand = new AsyncRelayCommand(SaveAsync, () => HasChanges);
        RevertCommand = new RelayCommand(LoadFromSettings, () => HasChanges);
        BrowseFiveMCommand = new RelayCommand(() => Browse(isFiveM: true));
        BrowseGtaCommand = new RelayCommand(() => Browse(isFiveM: false));
        ClearFiveMCommand = new RelayCommand(() => FiveMPath = string.Empty, () => FiveMPath.Length > 0);
        ClearGtaCommand = new RelayCommand(() => GtaPath = string.Empty, () => GtaPath.Length > 0);
        OpenLogsCommand = new RelayCommand(() => Open(_paths.LogDirectory));
        OpenDataCommand = new RelayCommand(() => Open(_paths.DataRoot));

        _state.PropertyChanged += OnStateChanged;
        _loc.LanguageChanged += (_, _) => OnPropertyChanged(string.Empty);
        LoadFromSettings();
    }

    public override PageKey Page => PageKey.Settings;

    public AsyncRelayCommand SaveCommand { get; }

    public ICommand RevertCommand { get; }

    public ICommand BrowseFiveMCommand { get; }

    public ICommand BrowseGtaCommand { get; }

    public ICommand ClearFiveMCommand { get; }

    public ICommand ClearGtaCommand { get; }

    public ICommand OpenLogsCommand { get; }

    public ICommand OpenDataCommand { get; }

    public string Version => AppInfo.DisplayVersion;

    public string AboutText => _loc.Format("Settings.AboutText", AppInfo.DisplayVersion);

    public string LogDirectory => _paths.LogDirectory;

    public string DataDirectory => _paths.DataRoot;

    public bool IsHungarian
    {
        get => _language == "hu";
        set
        {
            if (value)
            {
                SetLanguage("hu");
            }
        }
    }

    public bool IsEnglish
    {
        get => _language == "en";
        set
        {
            if (value)
            {
                SetLanguage("en");
            }
        }
    }

    public string FiveMPath
    {
        get => _fiveMPath;
        set
        {
            if (SetProperty(ref _fiveMPath, value ?? string.Empty))
            {
                OnChanged();
                OnPropertyChanged(nameof(FiveMPathError));
            }
        }
    }

    public string GtaPath
    {
        get => _gtaPath;
        set
        {
            if (SetProperty(ref _gtaPath, value ?? string.Empty))
            {
                OnChanged();
                OnPropertyChanged(nameof(GtaPathError));
            }
        }
    }

    public string? FiveMPathError => FiveMPath.Length > 0 && !_detection.IsValidFiveMDirectory(FiveMPath.Trim())
        ? _loc.Get("Notify.InvalidFiveMPath")
        : null;

    public string? GtaPathError => GtaPath.Length > 0 && !_detection.IsValidGtaVDirectory(GtaPath.Trim())
        ? _loc.Get("Notify.InvalidGtaPath")
        : null;

    public bool ScanOnStartup
    {
        get => _scanOnStartup;
        set
        {
            if (SetProperty(ref _scanOnStartup, value))
            {
                OnChanged();
            }
        }
    }

    public string DetectedFiveMText => DetectedText(_state.Games.FiveM);

    public string DetectedGtaText => DetectedText(_state.Games.GtaV);

    public bool HasChanges
    {
        get
        {
            var current = _settings.Current;
            return _language != current.Language
                   || NormalizeInput(_fiveMPath) != current.FiveMPathOverride
                   || NormalizeInput(_gtaPath) != current.GtaVPathOverride
                   || _scanOnStartup != current.ScanOnStartup;
        }
    }

    public override void OnNavigatedTo()
    {
        if (!HasChanges)
        {
            LoadFromSettings();
        }
    }

    private void LoadFromSettings()
    {
        var current = _settings.Current;
        _language = current.Language;
        _fiveMPath = current.FiveMPathOverride ?? string.Empty;
        _gtaPath = current.GtaVPathOverride ?? string.Empty;
        _scanOnStartup = current.ScanOnStartup;
        OnPropertyChanged(string.Empty);
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        if (FiveMPathError is not null || GtaPathError is not null)
        {
            _notifications.Notify(FiveMPathError ?? GtaPathError!, NotificationLevel.Warning);
            return;
        }

        var previous = _settings.Current;
        var updated = previous.Clone();
        updated.Language = _language;
        updated.FiveMPathOverride = NormalizeInput(_fiveMPath);
        updated.GtaVPathOverride = NormalizeInput(_gtaPath);
        updated.ScanOnStartup = _scanOnStartup;

        var pathsChanged = updated.FiveMPathOverride != previous.FiveMPathOverride
                           || updated.GtaVPathOverride != previous.GtaVPathOverride;
        var languageChanged = updated.Language != previous.Language;

        try
        {
            await _settings.SaveAsync(updated, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Error(ex, "Saving settings failed");
            _notifications.Notify(_loc.Format("Notify.SettingsSaveFailed", ex.Message), NotificationLevel.Error);
            return;
        }

        if (languageChanged)
        {
            _loc.SetLanguage(updated.Language);
        }

        LoadFromSettings();
        _notifications.Notify(_loc.Get("Notify.SettingsSaved"), NotificationLevel.Success);

        if (pathsChanged)
        {
            await _scan.ScanAsync(ct);
        }
    }

    private void Browse(bool isFiveM)
    {
        var current = isFiveM ? FiveMPath : GtaPath;
        var detected = isFiveM ? _state.Games.FiveM.Path : _state.Games.GtaV.Path;
        var initial = current.Length > 0 ? current : detected;
        var title = _loc.Get(isFiveM ? "Dialog.SelectFiveMFolder" : "Dialog.SelectGtaFolder");

        var selected = _dialogs.PickFolder(title, initial);
        if (selected is null)
        {
            return;
        }

        if (isFiveM)
        {
            FiveMPath = selected;
        }
        else
        {
            GtaPath = selected;
        }
    }

    private void Open(string path)
    {
        Directory.CreateDirectory(path);
        if (!_shell.OpenFolder(path))
        {
            _notifications.Notify(_loc.Format("Notify.FolderNotFound", path), NotificationLevel.Warning);
        }
    }

    private void SetLanguage(string code)
    {
        if (_language == code)
        {
            return;
        }

        _language = code;
        OnPropertyChanged(nameof(IsHungarian));
        OnPropertyChanged(nameof(IsEnglish));
        OnChanged();
    }

    private void OnChanged()
    {
        OnPropertyChanged(nameof(HasChanges));
        CommandManager.InvalidateRequerySuggested();
    }

    private string DetectedText(InstallationInfo info)
    {
        if (!_state.HasScanned)
        {
            return _loc.Get("Common.NotScanned");
        }

        return info.IsInstalled
            ? _loc.Format("Settings.Detected", info.Path, DisplayText.Source(_loc, info.Source))
            : _loc.Get("Settings.NotDetected");
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(DetectedFiveMText));
        OnPropertyChanged(nameof(DetectedGtaText));
    }

    private static string? NormalizeInput(string value)
    {
        var trimmed = value.Trim().Trim('"').TrimEnd('\\', '/');
        return trimmed.Length == 0 ? null : trimmed;
    }
}
