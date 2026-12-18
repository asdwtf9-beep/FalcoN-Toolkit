using System.Windows.Threading;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;

namespace FalcoN.Toolkit.ViewModels;

/// <summary>
/// Valós idejű rendszerterhelés (CPU, RAM). Csak akkor mér, amikor az oldal látható.
/// </summary>
public sealed class PerformanceMonitorViewModel : PageViewModelBase
{
    private const int HistoryLength = 60;

    private readonly ISystemUsageService _usage;
    private readonly IFiveMProcessService _process;
    private readonly ILocalizationService _loc;
    private readonly DispatcherTimer _timer;
    private int _tick;
    private double _cpuPercent;
    private double _memoryPercent;
    private string _memoryText = DisplayText.Placeholder;
    private bool? _fiveMRunning;
    private IReadOnlyList<double> _cpuHistory = [];
    private IReadOnlyList<double> _memoryHistory = [];
    private readonly Queue<double> _cpuQueue = new();
    private readonly Queue<double> _memoryQueue = new();

    public PerformanceMonitorViewModel(ISystemUsageService usage, IFiveMProcessService process, ILocalizationService loc)
    {
        _usage = usage;
        _process = process;
        _loc = loc;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) => await SampleAsync();
        _loc.LanguageChanged += (_, _) => OnPropertyChanged(nameof(FiveMStatusText));
    }

    public override PageKey Page => PageKey.PerformanceMonitor;

    public double CpuPercent
    {
        get => _cpuPercent;
        private set
        {
            if (SetProperty(ref _cpuPercent, value))
            {
                OnPropertyChanged(nameof(CpuText));
            }
        }
    }

    public string CpuText => $"{CpuPercent:0}%";

    public double MemoryPercent
    {
        get => _memoryPercent;
        private set
        {
            if (SetProperty(ref _memoryPercent, value))
            {
                OnPropertyChanged(nameof(MemoryPercentText));
            }
        }
    }

    public string MemoryPercentText => $"{MemoryPercent:0}%";

    public string MemoryText
    {
        get => _memoryText;
        private set => SetProperty(ref _memoryText, value);
    }

    public IReadOnlyList<double> CpuHistory
    {
        get => _cpuHistory;
        private set => SetProperty(ref _cpuHistory, value);
    }

    public IReadOnlyList<double> MemoryHistory
    {
        get => _memoryHistory;
        private set => SetProperty(ref _memoryHistory, value);
    }

    public bool? FiveMRunning
    {
        get => _fiveMRunning;
        private set
        {
            if (SetProperty(ref _fiveMRunning, value))
            {
                OnPropertyChanged(nameof(FiveMStatusText));
            }
        }
    }

    public string FiveMStatusText => FiveMRunning switch
    {
        true => _loc.Get("FiveM.State.Running"),
        false => _loc.Get("FiveM.State.NotRunning"),
        null => DisplayText.Placeholder,
    };

    public override void OnNavigatedTo()
    {
        _usage.Sample(); // alapérték a CPU különbségszámításhoz
        _tick = 0;
        _timer.Start();
    }

    public override void OnNavigatedFrom() => _timer.Stop();

    private async Task SampleAsync()
    {
        var snapshot = _usage.Sample();
        if (snapshot is not null)
        {
            CpuPercent = snapshot.CpuPercent;
            MemoryPercent = snapshot.MemoryPercent;
            MemoryText = _loc.Format(
                "Perf.RamDetails",
                ByteSizeFormatter.Format(snapshot.MemoryUsedBytes),
                ByteSizeFormatter.Format(snapshot.MemoryTotalBytes));
            CpuHistory = Push(_cpuQueue, snapshot.CpuPercent);
            MemoryHistory = Push(_memoryQueue, snapshot.MemoryPercent);
        }

        // A folyamatlista lekérdezése drágább, ezért ritkábban.
        if (_tick++ % 3 == 0)
        {
            FiveMRunning = await Task.Run(_process.IsRunning);
        }
    }

    private static IReadOnlyList<double> Push(Queue<double> queue, double value)
    {
        queue.Enqueue(value);
        while (queue.Count > HistoryLength)
        {
            queue.Dequeue();
        }

        return queue.ToArray();
    }
}
