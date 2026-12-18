using System.Windows;
using System.Windows.Threading;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;
using FalcoN.Toolkit.ViewModels;
using Serilog;

namespace FalcoN.Toolkit;

/// <summary>
/// Belépési pont és kompozíciós gyökér (kézi függőség-injektálás, külső DI konténer nélkül).
/// </summary>
public partial class App : Application
{
    private INotificationService? _notifications;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var paths = AppPaths.CreateDefault();
        try
        {
            paths.EnsureCreated();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"FalcoN Toolkit could not create its data folders:\n{ex.Message}", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ConfigureLogging(paths);
        RegisterGlobalExceptionHandlers();
        Log.Information("{Product} {Version} starting on {Os} (.NET {Runtime}, 64-bit process: {Is64})",
            AppInfo.ProductName, AppInfo.Version, Environment.OSVersion.VersionString, Environment.Version, Environment.Is64BitProcess);

        try
        {
            // --- Szolgáltatások ---
            var registry = new WindowsRegistryReader();
            var gameEnv = GamePathEnvironment.CreateDefault();
            var settingsService = new SettingsService(paths.SettingsFile);
            var settings = await settingsService.LoadAsync();

            var localization = new LocalizationService();
            localization.SetLanguage(settings.Language);

            var notifications = new NotificationService();
            _notifications = notifications;
            notifications.SetStatus(localization.Get("Status.Starting"));

            var state = new AppState();
            var hardware = new HardwareService(registry);
            var process = new FiveMProcessService();
            var detection = new GameDetectionService(registry, gameEnv, process.GetRunningInstallDirectory);
            var backup = new BackupService(paths.BackupDirectory, gameEnv);
            var cache = new CacheAnalysisService();
            var usage = new SystemUsageService();
            var dialogs = new DialogService();
            var shell = new ShellService();
            var scan = new SystemScanService(hardware, detection, settingsService, notifications, localization, state);
            var backupWorkflow = new BackupWorkflowService(backup, state, dialogs, notifications, localization);

            // --- ViewModelek (lusta létrehozás navigációkor) ---
            PageViewModelBase CreatePage(PageKey key) => key switch
            {
                PageKey.Dashboard => new DashboardViewModel(state, settingsService, scan, backupWorkflow, shell, notifications, localization),
                PageKey.PerformanceMonitor => new PerformanceMonitorViewModel(usage, process, localization),
                PageKey.GraphicsTweaker => new GraphicsTweakerViewModel(),
                PageKey.FpsOptimizer => new FpsOptimizerViewModel(),
                PageKey.CacheManager => new CacheManagerViewModel(state, cache, shell, notifications, localization),
                PageKey.ConfigManager => new ConfigManagerViewModel(state, backup, backupWorkflow, shell, notifications, localization),
                PageKey.VisualTweaker => new VisualTweakerViewModel(),
                PageKey.Settings => new SettingsViewModel(settingsService, detection, scan, dialogs, shell, notifications, localization, state, paths),
                _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
            };

            var navigation = new NavigationService(CreatePage);
            var mainViewModel = new MainViewModel(navigation, notifications, state, process, localization);
            var window = new MainWindow(mainViewModel);
            MainWindow = window;
            window.Show();
            mainViewModel.Start();

            notifications.SetStatus(localization.Get("Status.Ready"));
            if (settings.ScanOnStartup)
            {
                await scan.ScanAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Startup failed");
            MessageBox.Show($"FalcoN Toolkit failed to start:\n{ex.Message}\n\nLog: {paths.LogDirectory}", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("{Product} exiting with code {Code}", AppInfo.ProductName, e.ApplicationExitCode);
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static void ConfigureLogging(AppPaths paths)
    {
        Log.Logger = new LoggerConfiguration()
#if DEBUG
            .MinimumLevel.Debug()
#else
            .MinimumLevel.Information()
#endif
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(paths.LogDirectory, "falcon-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Fatal(args.ExceptionObject as Exception, "Unhandled AppDomain exception (terminating: {Terminating})", args.IsTerminating);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unhandled UI exception");
        _notifications?.Notify(e.Exception.Message, NotificationLevel.Error);
        // A felhasználói felület működőképes marad; a hiba naplózva és jelezve.
        e.Handled = true;
    }
}
