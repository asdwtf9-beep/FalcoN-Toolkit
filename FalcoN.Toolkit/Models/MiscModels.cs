namespace FalcoN.Toolkit.Models;

public enum NotificationLevel
{
    Info,
    Success,
    Warning,
    Error,
}

public sealed record NotificationItem(string Message, NotificationLevel Level, DateTimeOffset Timestamp);

public sealed record SystemUsageSnapshot(double CpuPercent, ulong MemoryUsedBytes, ulong MemoryTotalBytes, double MemoryPercent);

public sealed record CacheLocationInfo(string Key, string Path, bool Exists, long SizeBytes, int FileCount);

public sealed record LanguageOption(string Code, string DisplayName);

public enum PageKey
{
    Dashboard,
    PerformanceMonitor,
    GraphicsTweaker,
    FpsOptimizer,
    CacheManager,
    ConfigManager,
    VisualTweaker,
    Settings,
}
