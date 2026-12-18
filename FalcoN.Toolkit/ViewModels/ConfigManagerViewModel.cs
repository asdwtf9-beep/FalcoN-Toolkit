using System.ComponentModel;
using System.Windows.Input;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;
using Serilog;

namespace FalcoN.Toolkit.ViewModels;

public sealed record BackupDisplay(BackupInfo Info, string DateText, string KindText, string DetailsText);

public sealed record ConfigFileDisplay(string Name, string Path, string Details);

/// <summary>
/// Biztonsági mentések listája, létrehozása és visszaállítása (megerősítéssel), valamint a felismert konfigurációs fájlok.
/// </summary>
public sealed class ConfigManagerViewModel : PageViewModelBase
{
    private readonly AppState _state;
    private readonly IBackupService _backup;
    private readonly IBackupWorkflowService _workflow;
    private readonly IShellService _shell;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _loc;
    private IReadOnlyList<BackupInfo> _rawBackups = [];
    private IReadOnlyList<BackupDisplay> _backups = [];
    private IReadOnlyList<ConfigFileDisplay> _configFiles = [];
    private BackupDisplay? _selectedBackup;

    public ConfigManagerViewModel(
        AppState state,
        IBackupService backup,
        IBackupWorkflowService workflow,
        IShellService shell,
        INotificationService notifications,
        ILocalizationService loc)
    {
        _state = state;
        _backup = backup;
        _workflow = workflow;
        _shell = shell;
        _notifications = notifications;
        _loc = loc;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        CreateBackupCommand = new AsyncRelayCommand(CreateBackupAsync);
        RestoreCommand = new AsyncRelayCommand(RestoreAsync, () => SelectedBackup is not null);
        OpenBackupFolderCommand = new RelayCommand(() =>
        {
            Directory.CreateDirectory(_backup.BackupRoot);
            if (!_shell.OpenFolder(_backup.BackupRoot))
            {
                _notifications.Notify(_loc.Format("Notify.FolderNotFound", _backup.BackupRoot), NotificationLevel.Warning);
            }
        });

        _state.PropertyChanged += OnStateChanged;
        _loc.LanguageChanged += (_, _) => BuildDisplay();
    }

    public override PageKey Page => PageKey.ConfigManager;

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand CreateBackupCommand { get; }

    public AsyncRelayCommand RestoreCommand { get; }

    public ICommand OpenBackupFolderCommand { get; }

    public string BackupRoot => _backup.BackupRoot;

    public IReadOnlyList<BackupDisplay> Backups
    {
        get => _backups;
        private set
        {
            if (SetProperty(ref _backups, value))
            {
                OnPropertyChanged(nameof(HasBackups));
            }
        }
    }

    public bool HasBackups => Backups.Count > 0;

    public BackupDisplay? SelectedBackup
    {
        get => _selectedBackup;
        set
        {
            if (SetProperty(ref _selectedBackup, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public IReadOnlyList<ConfigFileDisplay> ConfigFiles
    {
        get => _configFiles;
        private set
        {
            if (SetProperty(ref _configFiles, value))
            {
                OnPropertyChanged(nameof(HasConfigFiles));
            }
        }
    }

    public bool HasConfigFiles => ConfigFiles.Count > 0;

    public override void OnNavigatedTo() => _ = RefreshCommand.ExecuteAsync();

    private async Task RefreshAsync(CancellationToken ct)
    {
        try
        {
            _rawBackups = await _backup.ListBackupsAsync(ct);
            BuildDisplay();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Could not list backups");
            _notifications.Notify(_loc.Format("Notify.BackupListFailed", ex.Message), NotificationLevel.Error);
        }
    }

    private async Task CreateBackupAsync(CancellationToken ct)
    {
        await _workflow.CreateManualBackupAsync(ct);
        await RefreshAsync(ct);
    }

    private async Task RestoreAsync(CancellationToken ct)
    {
        if (SelectedBackup is null)
        {
            return;
        }

        await _workflow.RestoreWithConfirmationAsync(SelectedBackup.Info, ct);
        await RefreshAsync(ct);
    }

    private void BuildDisplay()
    {
        var selectedId = SelectedBackup?.Info.Id;
        Backups = _rawBackups.Select(b => new BackupDisplay(
                b,
                b.CreatedAt.LocalDateTime.ToString("yyyy. MM. dd. HH:mm:ss"),
                DisplayText.BackupKind(_loc, b.Kind),
                $"{_loc.Format("Config.FilesCount", b.FileCount)} · {ByteSizeFormatter.Format(b.TotalBytes)}"))
            .ToList();
        SelectedBackup = Backups.FirstOrDefault(b => b.Info.Id == selectedId);

        ConfigFiles = _backup.GetCandidateFiles(_state.Games)
            .Select(path =>
            {
                var info = new FileInfo(path);
                var details = info.Exists
                    ? $"{ByteSizeFormatter.Format(info.Length)} · {info.LastWriteTime:g}"
                    : _loc.Get("Common.NotFound");
                return new ConfigFileDisplay(info.Name, path, details);
            })
            .ToList();
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppState.Games))
        {
            BuildDisplay();
        }
    }
}
