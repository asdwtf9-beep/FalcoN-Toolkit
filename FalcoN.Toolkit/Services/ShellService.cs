using System.ComponentModel;
using System.Diagnostics;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface IShellService
{
    /// <summary>Mappa megnyitása a Windows Intézőben. False, ha a mappa nem létezik vagy nem nyitható meg.</summary>
    bool OpenFolder(string? path);
}

public sealed class ShellService : IShellService
{
    public bool OpenFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            Log.Warning("Folder does not exist: {Path}", path);
            return false;
        }

        try
        {
            var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            psi.ArgumentList.Add(Path.GetFullPath(path));
            using var _ = Process.Start(psi);
            Log.Information("Opened folder {Path}", path);
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Log.Error(ex, "Could not open folder {Path}", path);
            return false;
        }
    }
}
