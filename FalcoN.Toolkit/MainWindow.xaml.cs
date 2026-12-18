using System.Windows;
using System.Windows.Media;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.ViewModels;

namespace FalcoN.Toolkit;

/// <summary>
/// Főablak. A code-behind csak tisztán nézeti logikát tartalmaz (ablakkezelés, reszponzív oldalsáv).
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Ez alatti szélességnél az oldalsáv ikonos (kompakt) módra vált.</summary>
    private const double CompactThreshold = 1100;

    public static readonly DependencyProperty IsCompactProperty =
        DependencyProperty.Register(nameof(IsCompact), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();

        SizeChanged += (_, _) => UpdateLayoutMode();
        StateChanged += (_, _) => UpdateWindowState();
        Closed += (_, _) => _viewModel.Dispose();
        Loaded += (_, _) =>
        {
            UpdateLayoutMode();
            UpdateWindowState();
        };
    }

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    private void UpdateLayoutMode()
    {
        var compact = ActualWidth < CompactThreshold;
        if (IsCompact != compact)
        {
            IsCompact = compact;
        }

        SidebarColumn.Width = new GridLength(compact ? 76 : 240);
    }

    private void UpdateWindowState()
    {
        if (WindowState == WindowState.Maximized)
        {
            // Maximalizált egyedi keretes ablak a képernyő szélén túlnyúlik a keret vastagságával.
            var frame = SystemParameters.WindowResizeBorderThickness;
            var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            var padded = NativeMethods.GetSystemMetrics(NativeMethods.SmCxPaddedBorder) / (scale > 0 ? scale : 1);
            RootBorder.Margin = new Thickness(frame.Left + padded, frame.Top + padded, frame.Right + padded, frame.Bottom + padded);
            RootBorder.BorderThickness = new Thickness(0);
            MaximizeButton.Content = "\uE923";
        }
        else
        {
            RootBorder.Margin = new Thickness(0);
            RootBorder.BorderThickness = new Thickness(1);
            MaximizeButton.Content = "\uE922";
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
