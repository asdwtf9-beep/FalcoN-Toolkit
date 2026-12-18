using System.Management;
using System.Runtime.InteropServices;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using Microsoft.Win32;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface IHardwareService
{
    Task<HardwareInfo> DetectAsync(CancellationToken ct = default);
}

/// <summary>
/// Hardverfelismerés WMI, registry és Win32 API segítségével. Minden lépés külön hibakezelt:
/// ami nem olvasható ki, az üresen marad — kitalált értéket nem ad vissza.
/// </summary>
public sealed class HardwareService : IHardwareService
{
    internal const string DisplayClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    private const string WindowsNtKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    private static readonly string[] VirtualAdapterMarkers = ["Microsoft Basic Display", "Microsoft Remote Display", "Microsoft Hyper-V Video"];

    private readonly IRegistryReader _registry;

    public HardwareService(IRegistryReader registry)
    {
        _registry = registry;
    }

    public Task<HardwareInfo> DetectAsync(CancellationToken ct = default) => Task.Run(() => Detect(ct), ct);

    private HardwareInfo Detect(CancellationToken ct)
    {
        var warnings = new List<string>();

        var cpu = Try(DetectCpu, "CPU", warnings);
        ct.ThrowIfCancellationRequested();
        var gpus = Try(DetectGpus, "GPU", warnings) ?? [];
        ct.ThrowIfCancellationRequested();
        var memory = Try(() => (ulong?)DetectTotalMemory(), "RAM", warnings) ?? 0;
        ct.ThrowIfCancellationRequested();
        var os = Try(DetectOs, "OS", warnings);

        var info = new HardwareInfo
        {
            Cpu = cpu,
            Gpus = gpus,
            TotalMemoryBytes = memory,
            Os = os,
            Warnings = warnings,
            DetectedAt = DateTimeOffset.Now,
        };

        Log.Information(
            "Hardware detected: CPU={Cpu}, GPUs={Gpus}, RAM={Ram}, OS={Os} {OsBuild}",
            cpu?.Name,
            string.Join(" | ", gpus.Select(g => $"{g.Name} ({g.DedicatedMemoryBytes?.ToString() ?? "n/a"} B)")),
            memory,
            os?.Name,
            os?.Build);

        return info;
    }

    private static T? Try<T>(Func<T?> action, string component, List<string> warnings)
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (ex is ManagementException or COMException or UnauthorizedAccessException or InvalidOperationException or TypeInitializationException or PlatformNotSupportedException)
        {
            Log.Warning(ex, "{Component} detection failed", component);
            warnings.Add(component);
            return default;
        }
    }

    private static CpuInfo? DetectCpu()
    {
        var rows = WmiQuery("Win32_Processor", "Name", "NumberOfCores", "NumberOfLogicalProcessors", "MaxClockSpeed");
        if (rows.Count == 0)
        {
            return null;
        }

        var name = (rows[0]["Name"] as string)?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        // Többprocesszoros rendszeren a magokat összeadjuk.
        var cores = rows.Sum(r => ToInt(r["NumberOfCores"]));
        var logical = rows.Sum(r => ToInt(r["NumberOfLogicalProcessors"]));
        var clock = ToInt(rows[0]["MaxClockSpeed"]);
        return new CpuInfo(CleanCpuName(name), cores, logical, clock);
    }

    /// <summary>
    /// "Intel(R) Core(TM) i7-10750H CPU @ 2.60GHz" → "Intel Core i7-10750H" (az órajel külön jelenik meg).
    /// </summary>
    internal static string CleanCpuName(string name)
    {
        var cleaned = name
            .Replace("(R)", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("(TM)", string.Empty, StringComparison.OrdinalIgnoreCase);
        var at = cleaned.IndexOf(" @", StringComparison.Ordinal);
        if (at > 0)
        {
            cleaned = cleaned[..at];
        }

        cleaned = CollapseWhitespace(cleaned);
        if (cleaned.EndsWith(" CPU", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[..^4];
        }

        foreach (var suffix in new[] { " Processor", "-Core Processor" })
        {
            if (cleaned.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && cleaned.Length > suffix.Length + 8)
            {
                cleaned = cleaned[..^suffix.Length];
            }
        }

        return cleaned.Trim();
    }

    private IReadOnlyList<GpuInfo> DetectGpus()
    {
        var rows = WmiQuery("Win32_VideoController", "Name", "AdapterRAM", "DriverVersion");
        var registryMemory = ReadDisplayAdapterMemoryFromRegistry();

        var gpus = new List<GpuInfo>();
        foreach (var row in rows)
        {
            var name = (row["Name"] as string)?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            ulong? memory = registryMemory.TryGetValue(name, out var regMem) ? regMem : null;
            if (memory is null && ToULong(row["AdapterRAM"]) is { } adapterRam and > 0)
            {
                // Az AdapterRAM 32 bites, 4 GB felett pontatlan — csak tartalékként használjuk.
                memory = adapterRam;
            }

            gpus.Add(new GpuInfo(name, memory, row["DriverVersion"] as string));
        }

        // Virtuális / alap kijelzőadaptereket csak akkor rejtünk el, ha van valódi GPU.
        var physical = gpus.Where(g => !VirtualAdapterMarkers.Any(m => g.Name.Contains(m, StringComparison.OrdinalIgnoreCase))).ToList();
        return physical.Count > 0 ? physical : gpus;
    }

    /// <summary>
    /// A pontos (64 bites) VRAM méret a megjelenítő-osztály registry kulcsában található: HardwareInformation.qwMemorySize.
    /// </summary>
    private Dictionary<string, ulong> ReadDisplayAdapterMemoryFromRegistry()
    {
        var result = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
        foreach (var sub in _registry.GetSubKeyNames(RegistryHive.LocalMachine, DisplayClassKey))
        {
            if (sub.Length != 4 || !sub.All(char.IsDigit))
            {
                continue;
            }

            var key = DisplayClassKey + "\\" + sub;
            var desc = _registry.GetString(RegistryHive.LocalMachine, key, "DriverDesc");
            if (string.IsNullOrWhiteSpace(desc))
            {
                continue;
            }

            var memory = ToRegistryMemory(_registry.GetValue(RegistryHive.LocalMachine, key, "HardwareInformation.qwMemorySize"))
                         ?? ToRegistryMemory(_registry.GetValue(RegistryHive.LocalMachine, key, "HardwareInformation.MemorySize"));
            if (memory is > 0)
            {
                result[desc.Trim()] = result.TryGetValue(desc.Trim(), out var existing) ? Math.Max(existing, memory.Value) : memory.Value;
            }
        }

        return result;
    }

    internal static ulong? ToRegistryMemory(object? value) => value switch
    {
        long l when l > 0 => (ulong)l,
        int i when i != 0 => unchecked((uint)i),
        byte[] b when b.Length >= 8 => BitConverter.ToUInt64(b, 0),
        byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
        _ => null,
    };

    private static ulong DetectTotalMemory()
    {
        // Telepített fizikai memória (pl. 16 GB), nem a rendszer számára elérhető mennyiség.
        if (NativeMethods.GetPhysicallyInstalledSystemMemory(out var kilobytes) && kilobytes > 0)
        {
            return kilobytes * 1024;
        }

        var status = NativeMethods.MemoryStatusEx.Create();
        return NativeMethods.GlobalMemoryStatusEx(ref status) ? status.TotalPhys : 0;
    }

    private OsInfo? DetectOs()
    {
        string? caption = null;
        string? build = null;
        string? architecture = null;

        try
        {
            var rows = WmiQuery("Win32_OperatingSystem", "Caption", "BuildNumber", "OSArchitecture");
            if (rows.Count > 0)
            {
                caption = rows[0]["Caption"] as string;
                build = rows[0]["BuildNumber"] as string;
                architecture = rows[0]["OSArchitecture"] as string;
            }
        }
        catch (Exception ex) when (ex is ManagementException or COMException)
        {
            Log.Warning(ex, "WMI OS query failed, falling back to registry");
        }

        var productName = _registry.GetString(RegistryHive.LocalMachine, WindowsNtKey, "ProductName");
        var displayVersion = _registry.GetString(RegistryHive.LocalMachine, WindowsNtKey, "DisplayVersion")
                             ?? _registry.GetString(RegistryHive.LocalMachine, WindowsNtKey, "ReleaseId");
        build ??= _registry.GetString(RegistryHive.LocalMachine, WindowsNtKey, "CurrentBuildNumber")
                  ?? Environment.OSVersion.Version.Build.ToString();
        var ubr = _registry.GetValue(RegistryHive.LocalMachine, WindowsNtKey, "UBR") is int u ? u : (int?)null;

        var buildNumber = WindowsVersionHelper.ParseBuild(build);
        var name = WindowsVersionHelper.NormalizeProductName(caption ?? productName, buildNumber);
        var fullBuild = ubr is not null ? $"{build}.{ubr}" : build;
        architecture ??= Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit";

        return new OsInfo(name, displayVersion, fullBuild, architecture.Trim());
    }

    private static List<Dictionary<string, object?>> WmiQuery(string wmiClass, params string[] properties)
    {
        var list = new List<Dictionary<string, object?>>();
        using var searcher = new ManagementObjectSearcher($"SELECT {string.Join(",", properties)} FROM {wmiClass}");
        searcher.Options.Timeout = TimeSpan.FromSeconds(10);
        using var collection = searcher.Get();
        foreach (var item in collection)
        {
            using (item)
            {
                var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in properties)
                {
                    try
                    {
                        row[property] = item[property];
                    }
                    catch (ManagementException)
                    {
                        row[property] = null;
                    }
                }

                list.Add(row);
            }
        }

        return list;
    }

    private static int ToInt(object? value) => value switch
    {
        null => 0,
        int i => i,
        uint u => (int)Math.Min(u, int.MaxValue),
        ushort s => s,
        long l => (int)Math.Clamp(l, 0, int.MaxValue),
        _ => int.TryParse(value.ToString(), out var parsed) ? parsed : 0,
    };

    private static ulong? ToULong(object? value) => value switch
    {
        null => null,
        uint u => u,
        int i => unchecked((uint)i),
        ulong ul => ul,
        long l when l >= 0 => (ulong)l,
        _ => ulong.TryParse(value.ToString(), out var parsed) ? parsed : null,
    };

    private static string CollapseWhitespace(string value)
        => string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
