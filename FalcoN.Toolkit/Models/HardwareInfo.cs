namespace FalcoN.Toolkit.Models;

public sealed record CpuInfo(string Name, int Cores, int LogicalProcessors, int MaxClockMhz);

public sealed record GpuInfo(string Name, ulong? DedicatedMemoryBytes, string? DriverVersion);

public sealed record OsInfo(string Name, string? DisplayVersion, string Build, string Architecture);

/// <summary>
/// A számítógépről ténylegesen kiolvasott hardveradatok. Ami nem olvasható ki, az null / üres marad.
/// </summary>
public sealed class HardwareInfo
{
    public CpuInfo? Cpu { get; init; }

    public IReadOnlyList<GpuInfo> Gpus { get; init; } = [];

    /// <summary>Telepített fizikai memória bájtban (0 = ismeretlen).</summary>
    public ulong TotalMemoryBytes { get; init; }

    public OsInfo? Os { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];

    public DateTimeOffset DetectedAt { get; init; } = DateTimeOffset.Now;
}
