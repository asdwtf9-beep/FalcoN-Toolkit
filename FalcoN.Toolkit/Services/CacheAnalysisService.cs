using FalcoN.Toolkit.Models;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface ICacheAnalysisService
{
    Task<IReadOnlyList<CacheLocationInfo>> AnalyzeAsync(InstallationInfo fiveM, CancellationToken ct = default);
}

/// <summary>
/// A FiveM gyorsítótár mappáinak méretét méri. Csak olvas — semmit nem töröl.
/// </summary>
public sealed class CacheAnalysisService : ICacheAnalysisService
{
    /// <summary>Kulcs (lokalizációhoz) és relatív útvonal a FiveM.app mappán belül.</summary>
    internal static readonly (string Key, string RelativePath)[] Locations =
    [
        ("Cache.Loc.Cache", Path.Combine("data", "cache")),
        ("Cache.Loc.ServerCache", Path.Combine("data", "server-cache")),
        ("Cache.Loc.ServerCachePriv", Path.Combine("data", "server-cache-priv")),
        ("Cache.Loc.NuiStorage", Path.Combine("data", "nui-storage")),
        ("Cache.Loc.Crashes", "crashes"),
        ("Cache.Loc.Logs", "logs"),
    ];

    public Task<IReadOnlyList<CacheLocationInfo>> AnalyzeAsync(InstallationInfo fiveM, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fiveM);
        if (!fiveM.IsInstalled || fiveM.Path is null)
        {
            return Task.FromResult<IReadOnlyList<CacheLocationInfo>>([]);
        }

        var appDir = Path.Combine(fiveM.Path, "FiveM.app");
        return Task.Run<IReadOnlyList<CacheLocationInfo>>(
            () => Locations.Select(l => Measure(l.Key, Path.Combine(appDir, l.RelativePath), ct)).ToList(),
            ct);
    }

    internal static CacheLocationInfo Measure(string key, string path, CancellationToken ct)
    {
        if (!Directory.Exists(path))
        {
            return new CacheLocationInfo(key, path, false, 0, 0);
        }

        long size = 0;
        var count = 0;
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };

            foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", options))
            {
                ct.ThrowIfCancellationRequested();
                size += file.Length;
                count++;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Cache measurement incomplete for {Path}", path);
        }

        return new CacheLocationInfo(key, path, true, size, count);
    }
}
