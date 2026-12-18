using System.Diagnostics;
using FalcoN.Toolkit.Helpers;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface IFiveMProcessService
{
    bool IsRunning();

    /// <summary>A futó FiveM.exe mappája, ha a FiveM fut; egyébként null.</summary>
    string? GetRunningInstallDirectory();
}

/// <summary>
/// A FiveM futását a folyamatnevek alapján ellenőrzi. Az exe útvonalához csak
/// PROCESS_QUERY_LIMITED_INFORMATION jogot kér — a folyamat memóriájához nem fér hozzá.
/// </summary>
public sealed class FiveMProcessService : IFiveMProcessService
{
    public bool IsRunning() => FindFiveMProcessIds(mainOnly: false).Count > 0;

    public string? GetRunningInstallDirectory()
    {
        foreach (var id in FindFiveMProcessIds(mainOnly: true))
        {
            try
            {
                var exe = NativeMethods.TryGetProcessImagePath(id);
                if (!string.IsNullOrEmpty(exe))
                {
                    return Path.GetDirectoryName(exe);
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Could not query FiveM image path");
            }
        }

        return null;
    }

    private static List<int> FindFiveMProcessIds(bool mainOnly)
    {
        var result = new List<int>();
        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException)
        {
            Log.Debug(ex, "Process enumeration failed");
            return result;
        }

        foreach (var process in processes)
        {
            try
            {
                var name = process.ProcessName;
                if (mainOnly ? name.Equals("FiveM", StringComparison.OrdinalIgnoreCase) : IsFiveMProcessName(name))
                {
                    result.Add(process.Id);
                }
            }
            catch (InvalidOperationException)
            {
                // A folyamat időközben kilépett.
            }
            finally
            {
                process.Dispose();
            }
        }

        return result;
    }

    /// <summary>
    /// FiveM folyamatnevek: "FiveM", "FiveM_GTAProcess", "FiveM_b3095_GTAProcess", "FiveM_ChromeBrowser" stb.
    /// </summary>
    public static bool IsFiveMProcessName(string? name)
        => !string.IsNullOrEmpty(name) &&
           (name.Equals("FiveM", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("FiveM_", StringComparison.OrdinalIgnoreCase));
}
