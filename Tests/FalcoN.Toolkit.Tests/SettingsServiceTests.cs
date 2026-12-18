using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;

namespace FalcoN.Toolkit.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Missing_file_yields_defaults()
    {
        var service = new SettingsService(_temp.Combine("settings.json"));

        var settings = await service.LoadAsync();

        Assert.Equal("hu", settings.Language);
        Assert.True(settings.ScanOnStartup);
        Assert.Null(settings.FiveMPathOverride);
        Assert.Equal(OptimizationProfile.None, settings.ActiveProfile);
    }

    [Fact]
    public async Task Save_then_load_roundtrips()
    {
        var path = _temp.Combine("sub", "settings.json");
        var service = new SettingsService(path);
        await service.SaveAsync(new AppSettings { Language = "en", FiveMPathOverride = @"D:\Games\FiveM\", ScanOnStartup = false });

        var loaded = await new SettingsService(path).LoadAsync();

        Assert.Equal("en", loaded.Language);
        Assert.Equal(@"D:\Games\FiveM", loaded.FiveMPathOverride); // záró perjel normalizálva
        Assert.False(loaded.ScanOnStartup);
        Assert.Contains("\"Language\": \"en\"", File.ReadAllText(path));
    }

    [Fact]
    public async Task Corrupt_file_falls_back_to_defaults_and_is_quarantined()
    {
        var path = _temp.CreateFile("settings.json", "{ this is not json");
        var service = new SettingsService(path);

        var settings = await service.LoadAsync();

        Assert.Equal("hu", settings.Language);
        Assert.False(File.Exists(path));
        Assert.Single(Directory.GetFiles(_temp.Path, "settings.json.corrupt-*"));
    }

    [Fact]
    public async Task Unknown_language_is_normalized()
    {
        var path = _temp.CreateFile("settings.json", "{\"Language\":\"xx\",\"GtaVPathOverride\":\"   \"}");

        var settings = await new SettingsService(path).LoadAsync();

        Assert.Equal("hu", settings.Language);
        Assert.Null(settings.GtaVPathOverride);
    }

    [Fact]
    public async Task Save_raises_SettingsChanged()
    {
        var service = new SettingsService(_temp.Combine("settings.json"));
        AppSettings? received = null;
        service.SettingsChanged += (_, s) => received = s;

        await service.SaveAsync(new AppSettings { Language = "en" });

        Assert.Equal("en", received?.Language);
        Assert.Equal("en", service.Current.Language);
    }
}
