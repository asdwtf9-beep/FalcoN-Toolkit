namespace FalcoN.Toolkit.Helpers;

/// <summary>
/// Az alkalmazás saját adatmappái. Csak a felhasználói profilba ír, admin jog nem kell.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string dataRoot, string logDirectory)
    {
        DataRoot = dataRoot;
        LogDirectory = logDirectory;
    }

    public string DataRoot { get; }

    public string LogDirectory { get; }

    public string SettingsFile => Path.Combine(DataRoot, "settings.json");

    public string BackupDirectory => Path.Combine(DataRoot, "Backups");

    public static AppPaths CreateDefault()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new AppPaths(
            Path.Combine(roaming, AppInfo.ProductName),
            Path.Combine(local, AppInfo.ProductName, "Logs"));
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(LogDirectory);
        Directory.CreateDirectory(BackupDirectory);
    }
}
