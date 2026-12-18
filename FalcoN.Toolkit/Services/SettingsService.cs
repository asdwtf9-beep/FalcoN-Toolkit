using System.Text.Json;
using System.Text.Json.Serialization;
using FalcoN.Toolkit.Models;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface ISettingsService
{
    AppSettings Current { get; }

    event EventHandler<AppSettings>? SettingsChanged;

    Task<AppSettings> LoadAsync(CancellationToken ct = default);

    Task SaveAsync(AppSettings settings, CancellationToken ct = default);
}

/// <summary>
/// JSON alapú beállításkezelés. Sérült fájl esetén alapértékekkel indul és a hibás fájlt félreteszi.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly string[] SupportedLanguages = ["hu", "en"];

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SettingsService(string filePath)
    {
        _filePath = filePath;
    }

    public AppSettings Current { get; private set; } = new();

    public event EventHandler<AppSettings>? SettingsChanged;

    public async Task<AppSettings> LoadAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_filePath))
            {
                Log.Information("Settings file not found, using defaults: {Path}", _filePath);
                Current = new AppSettings();
                return Current.Clone();
            }

            try
            {
                await using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var loaded = await JsonSerializer.DeserializeAsync<AppSettings>(stream, JsonOptions, ct).ConfigureAwait(false);
                Current = Normalize(loaded ?? new AppSettings());
                Log.Information("Settings loaded from {Path}", _filePath);
            }
            catch (JsonException ex)
            {
                Log.Warning(ex, "Settings file is corrupt, falling back to defaults");
                QuarantineCorruptFile();
                Current = new AppSettings();
            }
            catch (IOException ex)
            {
                Log.Warning(ex, "Settings file could not be read, using defaults");
                Current = new AppSettings();
            }
            catch (UnauthorizedAccessException ex)
            {
                Log.Warning(ex, "Settings file access denied, using defaults");
                Current = new AppSettings();
            }

            return Current.Clone();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = Normalize(settings.Clone());

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Atomikus mentés: ideiglenes fájlba írás, majd csere.
            var tempPath = _filePath + ".tmp";
            await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, normalized, JsonOptions, ct).ConfigureAwait(false);
            }

            File.Move(tempPath, _filePath, overwrite: true);
            Current = normalized;
            Log.Information("Settings saved to {Path}", _filePath);
        }
        finally
        {
            _gate.Release();
        }

        SettingsChanged?.Invoke(this, normalized.Clone());
    }

    internal static AppSettings Normalize(AppSettings settings)
    {
        settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        settings.Language = SupportedLanguages.Contains(settings.Language?.ToLowerInvariant())
            ? settings.Language!.ToLowerInvariant()
            : "hu";
        settings.FiveMPathOverride = NormalizePath(settings.FiveMPathOverride);
        settings.GtaVPathOverride = NormalizePath(settings.GtaVPathOverride);
        if (!Enum.IsDefined(settings.ActiveProfile))
        {
            settings.ActiveProfile = OptimizationProfile.None;
        }

        return settings;
    }

    private static string? NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return path.Trim().Trim('"').TrimEnd('\\', '/');
    }

    private void QuarantineCorruptFile()
    {
        try
        {
            var target = $"{_filePath}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}";
            File.Move(_filePath, target, overwrite: true);
            Log.Information("Corrupt settings moved to {Target}", target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Could not quarantine corrupt settings file");
        }
    }
}
