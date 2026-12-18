using System.Globalization;
using System.Xml.Linq;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;

namespace FalcoN.Toolkit.Tests;

public sealed class HelperAndParserTests
{
    [Theory]
    [InlineData(0UL, "0 B")]
    [InlineData(1023UL, "1023 B")]
    [InlineData(1536UL, "1.5 KB")]
    [InlineData(6442450944UL, "6 GB")]
    [InlineData(12884901888UL, "12 GB")]
    public void ByteSizeFormatter_formats(ulong bytes, string expected)
        => Assert.Equal(expected, ByteSizeFormatter.Format(bytes, 1, CultureInfo.InvariantCulture));

    [Theory]
    [InlineData("Microsoft Windows 10 Pro", 19045, "Windows 10 Pro")]
    [InlineData("Windows 10 Pro", 22631, "Windows 11 Pro")]
    [InlineData("Microsoft Windows 11 Home", 26100, "Windows 11 Home")]
    [InlineData(null, 19045, "Windows")]
    public void WindowsVersionHelper_normalizes(string? name, int build, string expected)
        => Assert.Equal(expected, WindowsVersionHelper.NormalizeProductName(name, build));

    [Theory]
    [InlineData("Intel(R) Core(TM) i7-10750H CPU @ 2.60GHz", "Intel Core i7-10750H")]
    [InlineData("AMD Ryzen 7 5800X3D 8-Core Processor           ", "AMD Ryzen 7 5800X3D 8-Core")]
    [InlineData("13th Gen Intel(R) Core(TM) i5-13600K", "13th Gen Intel Core i5-13600K")]
    public void Cpu_name_is_cleaned(string raw, string expected)
        => Assert.Equal(expected, HardwareService.CleanCpuName(raw));

    [Fact]
    public void Registry_memory_values_are_decoded()
    {
        Assert.Equal(6442450944UL, HardwareService.ToRegistryMemory(6442450944L));
        Assert.Equal(4294967295UL, HardwareService.ToRegistryMemory(-1));
        Assert.Equal(8UL * 1024 * 1024 * 1024, HardwareService.ToRegistryMemory(BitConverter.GetBytes(8UL * 1024 * 1024 * 1024)));
        Assert.Null(HardwareService.ToRegistryMemory("x"));
    }

    [Fact]
    public void CitizenFx_ini_parser_reads_IVPath()
    {
        const string ini = "[Game]\r\n; comment\r\nIVPath=C:\\Games\\GTA V\r\nUpdateChannel=production\r\n";
        Assert.Equal(@"C:\Games\GTA V", CitizenFxIniParser.ReadGtaPath(ini));
        Assert.Null(CitizenFxIniParser.ReadGtaPath("[Game]\nUpdateChannel=production"));
    }

    [Fact]
    public void Steam_library_parser_reads_paths()
    {
        const string vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n\t}\n}";
        var paths = SteamLibraryParser.ReadLibraryPaths(vdf);
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\SteamLibrary"], paths);
    }

    [Fact]
    public void Epic_manifest_parser_handles_invalid_json()
    {
        Assert.Equal((null, null), EpicManifestParser.Read("not json"));
        Assert.Equal(("Grand Theft Auto V", @"D:\Epic\GTAV"), EpicManifestParser.Read("{\"DisplayName\":\"Grand Theft Auto V\",\"InstallLocation\":\"D:\\\\Epic\\\\GTAV\"}"));
    }

    [Theory]
    [InlineData("FiveM", true)]
    [InlineData("FiveM_b3258_GTAProcess", true)]
    [InlineData("FiveM_ChromeBrowser", true)]
    [InlineData("fivem", true)]
    [InlineData("FiveMLauncherHelper", false)]
    [InlineData("GTA5", false)]
    [InlineData(null, false)]
    public void FiveM_process_names_are_recognized(string? name, bool expected)
        => Assert.Equal(expected, FiveMProcessService.IsFiveMProcessName(name));

    [Fact]
    public void Cpu_percent_calculation()
    {
        Assert.Equal(0, SystemUsageService.CalculateCpuPercent(0, 0, 0));
        Assert.Equal(25, SystemUsageService.CalculateCpuPercent(idleDelta: 75, kernelDelta: 80, userDelta: 20), 3);
        Assert.Equal(100, SystemUsageService.CalculateCpuPercent(idleDelta: 0, kernelDelta: 50, userDelta: 50), 3);
    }

    [Fact]
    public void WidthToColumns_converter_clamps()
    {
        var c = new WidthToColumnsConverter();
        Assert.Equal(1, (int)c.Convert(100d, typeof(int), "300", CultureInfo.InvariantCulture));
        Assert.Equal(3, (int)c.Convert(950d, typeof(int), "300", CultureInfo.InvariantCulture));
        Assert.Equal(4, (int)c.Convert(5000d, typeof(int), "300", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Cache_analysis_measures_existing_folders()
    {
        using var temp = new TempDirectory();
        temp.CreateFile(@"FiveM\FiveM.app\data\cache\a.bin", new string('x', 100));
        temp.CreateFile(@"FiveM\FiveM.app\data\cache\sub\b.bin", new string('x', 50));
        var service = new CacheAnalysisService();

        var result = await service.AnalyzeAsync(InstallationInfo.Found(temp.Combine("FiveM"), DetectionSource.ManualOverride));

        var cache = Assert.Single(result, r => r.Key == "Cache.Loc.Cache");
        Assert.True(cache.Exists);
        Assert.Equal(150, cache.SizeBytes);
        Assert.Equal(2, cache.FileCount);
        Assert.All(result.Where(r => r.Key != "Cache.Loc.Cache"), r => Assert.False(r.Exists));
        Assert.Empty(await service.AnalyzeAsync(InstallationInfo.NotFound()));
    }

    /// <summary>A két nyelvi szótárnak pontosan ugyanazokat a kulcsokat kell tartalmaznia.</summary>
    [Fact]
    public void Language_dictionaries_have_identical_keys()
    {
        var dir = FindProjectDir();
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        HashSet<string> Keys(string lang) => XDocument.Load(Path.Combine(dir, "Resources", "Strings", $"Strings.{lang}.xaml"))
            .Descendants().Select(e => (string?)e.Attribute(x + "Key")).OfType<string>().ToHashSet();

        var hu = Keys("hu");
        var en = Keys("en");
        Assert.Empty(hu.Except(en));
        Assert.Empty(en.Except(hu));
    }

    /// <summary>Minden kódban vagy XAML-ben hivatkozott szövegkulcs létezik a szótárban.</summary>
    [Fact]
    public void All_referenced_string_keys_exist()
    {
        var dir = FindProjectDir();
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var keys = XDocument.Load(Path.Combine(dir, "Resources", "Strings", "Strings.hu.xaml"))
            .Descendants().Select(e => (string?)e.Attribute(x + "Key")).OfType<string>().ToHashSet();

        var referenced = new HashSet<string>();
        var dyn = new System.Text.RegularExpressions.Regex(@"DynamicResource\s+([A-Za-z0-9_.]+)\}");
        foreach (var file in Directory.EnumerateFiles(dir, "*.xaml", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            foreach (System.Text.RegularExpressions.Match m in dyn.Matches(File.ReadAllText(file)))
            {
                referenced.Add(m.Groups[1].Value);
            }
        }

        var code = new System.Text.RegularExpressions.Regex(@"(?:Get|Format)\(\s*""([A-Za-z0-9_.]+)""");
        foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            foreach (System.Text.RegularExpressions.Match m in code.Matches(File.ReadAllText(file)))
            {
                referenced.Add(m.Groups[1].Value);
            }
        }

        // Enum-alapú dinamikus kulcsok
        referenced.UnionWith(Enum.GetNames<DetectionSource>().Select(n => $"Source.{n}"));
        referenced.UnionWith(Enum.GetNames<OptimizationProfile>().Select(n => $"Profile.{n}"));
        referenced.UnionWith(Enum.GetNames<FiveMRunState>().Select(n => $"FiveM.State.{n}"));
        referenced.UnionWith(Enum.GetNames<BackupKind>().Select(n => $"Backup.Kind.{n}"));
        referenced.UnionWith(CacheAnalysisService.Locations.Select(l => l.Key));
        referenced.UnionWith(Enum.GetNames<PageKey>().Select(n => $"Nav.{n}"));

        var missing = referenced.Except(keys).OrderBy(k => k).ToList();
        Assert.True(missing.Count == 0, "Missing string keys: " + string.Join(", ", missing));
    }

    private static string FindProjectDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "FalcoN.Toolkit", "Resources")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "FalcoN.Toolkit");
    }
}
