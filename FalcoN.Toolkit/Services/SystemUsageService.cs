using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface ISystemUsageService
{
    /// <summary>Rendszerszintű CPU és memória terhelés (két mintavétel közti különbség alapján).</summary>
    SystemUsageSnapshot? Sample();
}

/// <summary>
/// Rendszerszintű terhelés a dokumentált GetSystemTimes / GlobalMemoryStatusEx API-kkal.
/// Más folyamatok memóriáját nem olvassa.
/// </summary>
public sealed class SystemUsageService : ISystemUsageService
{
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;
    private bool _hasBaseline;

    public SystemUsageSnapshot? Sample()
    {
        try
        {
            double cpu = 0;
            if (NativeMethods.GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            {
                var idle = idleFt.ToUInt64();
                var kernel = kernelFt.ToUInt64();
                var user = userFt.ToUInt64();
                if (_hasBaseline)
                {
                    cpu = CalculateCpuPercent(idle - _lastIdle, kernel - _lastKernel, user - _lastUser);
                }

                _lastIdle = idle;
                _lastKernel = kernel;
                _lastUser = user;
                _hasBaseline = true;
            }

            var memory = NativeMethods.MemoryStatusEx.Create();
            if (!NativeMethods.GlobalMemoryStatusEx(ref memory))
            {
                return null;
            }

            var used = memory.TotalPhys - memory.AvailPhys;
            var memPercent = memory.TotalPhys == 0 ? 0 : used * 100.0 / memory.TotalPhys;
            return new SystemUsageSnapshot(cpu, used, memory.TotalPhys, memPercent);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "System usage sampling failed");
            return null;
        }
    }

    /// <summary>
    /// A kernel idő tartalmazza az üresjárati időt is.
    /// </summary>
    internal static double CalculateCpuPercent(ulong idleDelta, ulong kernelDelta, ulong userDelta)
    {
        var total = kernelDelta + userDelta;
        if (total == 0)
        {
            return 0;
        }

        var busy = total > idleDelta ? total - idleDelta : 0;
        return Math.Clamp(busy * 100.0 / total, 0, 100);
    }
}
