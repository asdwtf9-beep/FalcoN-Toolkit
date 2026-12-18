using System.ComponentModel;
using System.Windows.Input;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;
using Serilog;

namespace FalcoN.Toolkit.ViewModels;

public sealed record CacheLocationDisplay(string Name, string Path, bool Exists, string SizeText, string FilesText);

/// <summary>
/// Gyorsítótár-elemzés (csak olvasás). A tisztítás a következő fázisban készül el.
/// </summary>
public sealed class CacheManagerViewModel : PageViewModelBase
{
    private readonly AppState _state;
    private readonly ICacheAnalysisService _cache;
    private readonly IShellService _shell;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _loc;
    private IReadOnlyList<CacheLocationInfo> _raw = [];
    private IReadOnlyList<CacheLocationDisplay> _locations = [];
    private string _totalText = DisplayText.Placeholder;
    private bool _isAnalyzing;
    private bool _isDirty = true;

    public CacheManagerViewModel(AppState state, ICacheAnalysisService cache, IShellService shell, INotificationService notifications, ILocalizationService loc)
    {
        _state = state;
        _cache = cache;
        _shell = shell;
        _notifications = notifications;
        _loc = loc;

        RefreshCommand = new AsyncRelayCommand(AnalyzeAsync, () => FiveMInstalled);
        OpenFolderCommand = new RelayCommand(OpenFolder, p => p is string s && Directory.Exists(s));

        _state.PropertyChanged += OnStateChanged;
        _loc.LanguageChanged += (_, _) => BuildDisplay();
    }

    public override PageKey Page => PageKey.CacheManager;

    public AsyncRelayCommand RefreshCommand { get; }

    public ICommand OpenFolderCommand { get; }

    public bool FiveMInstalled => _state.Games.FiveM.IsInstalled;

    public IReadOnlyList<CacheLocationDisplay> Locations
    {
        get => _locations;
        private set => SetProperty(ref _locations, value);
    }

    public string TotalText
    {
        get => _totalText;
        private set => SetProperty(ref _totalText, value);
    }

    public bool IsAnalyzing
    {
        get => _isAnalyzing;
        private set => SetProperty(ref _isAnalyzing, value);
    }

    public override void OnNavigatedTo()
    {
        if (_isDirty && FiveMInstalled)
        {
            _ = RefreshCommand.ExecuteAsync();
        }
    }

    private async Task AnalyzeAsync(CancellationToken ct)
    {
        IsAnalyzing = true;
        try
        {
            _raw = await _cache.AnalyzeAsync(_state.Games.FiveM, ct);
            _isDirty = false;
            BuildDisplay();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Cache analysis failed");
            _notifications.Notify(_loc.Format("Notify.CacheFailed", ex.Message), NotificationLevel.Error);
        }
        finally
        {
            IsAnalyzing = false;
        }
    }

    private void BuildDisplay()
    {
        Locations = _raw.Select(l => new CacheLocationDisplay(
                _loc.Get(l.Key),
                l.Path,
                l.Exists,
                l.Exists ? ByteSizeFormatter.Format(l.SizeBytes) : _loc.Get("Cache.Missing"),
                l.Exists ? _loc.Format("Config.FilesCount", l.FileCount) : string.Empty))
            .ToList();
        TotalText = _raw.Count == 0
            ? DisplayText.Placeholder
            : _loc.Format("Cache.Total", ByteSizeFormatter.Format(_raw.Sum(l => l.SizeBytes)));
    }

    private void OpenFolder(object? parameter)
    {
        if (!_shell.OpenFolder(parameter as string))
        {
            _notifications.Notify(_loc.Format("Notify.FolderNotFound", parameter), NotificationLevel.Warning);
        }
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppState.Games))
        {
            _isDirty = true;
            _raw = [];
            BuildDisplay();
            OnPropertyChanged(nameof(FiveMInstalled));
            CommandManager.InvalidateRequerySuggested();
        }
    }
}
