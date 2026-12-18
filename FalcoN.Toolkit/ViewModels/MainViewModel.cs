using System.ComponentModel;
using System.Windows.Input;
using System.Windows.Threading;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;
using Serilog;

namespace FalcoN.Toolkit.ViewModels;

/// <summary>
/// A főablak ViewModelje: navigáció, felső sáv (FiveM állapot) és állapotsor.
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan ProcessPollInterval = TimeSpan.FromSeconds(3);

    private readonly ILocalizationService _loc;
    private readonly AppState _state;
    private readonly IFiveMProcessService _process;
    private readonly DispatcherTimer _processTimer;
    private NavigationItem? _selectedNavigationItem;
    private FiveMRunState _fiveMState = FiveMRunState.Unknown;
    private bool _processCheckRunning;
    private bool _isNotificationsOpen;

    public MainViewModel(
        NavigationService navigation,
        NotificationService notifications,
        AppState state,
        IFiveMProcessService process,
        ILocalizationService loc)
    {
        Navigation = navigation;
        Notifications = notifications;
        _state = state;
        _process = process;
        _loc = loc;

        NavigationItems =
        [
            new NavigationItem(PageKey.Dashboard, "Nav.Dashboard", "\uE80F", false),
            new NavigationItem(PageKey.PerformanceMonitor, "Nav.PerformanceMonitor", "\uE9D9", false),
            new NavigationItem(PageKey.GraphicsTweaker, "Nav.GraphicsTweaker", "\uE7F4", true),
            new NavigationItem(PageKey.FpsOptimizer, "Nav.FpsOptimizer", "\uE945", true),
            new NavigationItem(PageKey.CacheManager, "Nav.CacheManager", "\uEDA2", false),
            new NavigationItem(PageKey.ConfigManager, "Nav.ConfigManager", "\uE8A5", false),
            new NavigationItem(PageKey.VisualTweaker, "Nav.VisualTweaker", "\uE790", true),
            new NavigationItem(PageKey.Settings, "Nav.Settings", "\uE713", false),
        ];

        OpenSettingsCommand = new RelayCommand(() => Navigation.Navigate(PageKey.Settings));
        ClearNotificationsCommand = new RelayCommand(() => Notifications.Clear(), () => Notifications.Count > 0);

        Navigation.Navigated += OnNavigated;
        _loc.LanguageChanged += OnLanguageChanged;
        _state.PropertyChanged += OnStateChanged;

        _processTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = ProcessPollInterval };
        _processTimer.Tick += async (_, _) => await RefreshFiveMStateAsync();

        RefreshTitles();
    }

    public NavigationService Navigation { get; }

    public NotificationService Notifications { get; }

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    public string Version => AppInfo.DisplayVersion;

    public ICommand OpenSettingsCommand { get; }

    public ICommand ClearNotificationsCommand { get; }

    public NavigationItem? SelectedNavigationItem
    {
        get => _selectedNavigationItem;
        set
        {
            // A ListBox ideiglenesen null-t is küldhet; azt figyelmen kívül hagyjuk.
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _selectedNavigationItem, value))
            {
                Navigation.Navigate(value.Key);
            }
        }
    }

    public bool IsNotificationsOpen
    {
        get => _isNotificationsOpen;
        set => SetProperty(ref _isNotificationsOpen, value);
    }

    public FiveMRunState FiveMState
    {
        get => _fiveMState;
        private set
        {
            if (SetProperty(ref _fiveMState, value))
            {
                OnPropertyChanged(nameof(FiveMStatusText));
            }
        }
    }

    public string FiveMStatusText => _loc.Get($"FiveM.State.{FiveMState}");

    public void Start()
    {
        Navigation.Navigate(PageKey.Dashboard);
        _processTimer.Start();
        _ = RefreshFiveMStateAsync();
    }

    public void Dispose()
    {
        _processTimer.Stop();
        Navigation.Navigated -= OnNavigated;
        _loc.LanguageChanged -= OnLanguageChanged;
        _state.PropertyChanged -= OnStateChanged;
        Navigation.CurrentViewModel?.OnNavigatedFrom();
    }

    internal async Task RefreshFiveMStateAsync()
    {
        if (_processCheckRunning)
        {
            return;
        }

        _processCheckRunning = true;
        try
        {
            var running = await Task.Run(_process.IsRunning);
            FiveMState = running switch
            {
                true => FiveMRunState.Running,
                false when !_state.HasScanned => FiveMRunState.Unknown,
                false when !_state.Games.FiveM.IsInstalled => FiveMRunState.NotInstalled,
                _ => FiveMRunState.NotRunning,
            };
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "FiveM state refresh failed");
            FiveMState = FiveMRunState.Unknown;
        }
        finally
        {
            _processCheckRunning = false;
        }
    }

    private void OnNavigated(object? sender, PageKey page)
    {
        var item = NavigationItems.FirstOrDefault(i => i.Key == page);
        if (item is not null && !ReferenceEquals(item, _selectedNavigationItem))
        {
            _selectedNavigationItem = item;
            OnPropertyChanged(nameof(SelectedNavigationItem));
        }
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.Games) or nameof(AppState.HasScanned))
        {
            _ = RefreshFiveMStateAsync();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshTitles();
        OnPropertyChanged(nameof(FiveMStatusText));
    }

    private void RefreshTitles()
    {
        foreach (var item in NavigationItems)
        {
            item.RefreshTitle(_loc);
        }
    }
}
