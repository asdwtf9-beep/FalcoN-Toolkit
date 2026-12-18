using System.Globalization;
using System.Windows;
using FalcoN.Toolkit.Models;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface ILocalizationService
{
    string CurrentLanguage { get; }

    IReadOnlyList<LanguageOption> Languages { get; }

    event EventHandler? LanguageChanged;

    void SetLanguage(string code);

    string Get(string key);

    string Format(string key, params object?[] args);
}

/// <summary>
/// Nyelvváltás futásidőben: a Resources/Strings/Strings.{nyelv}.xaml szótár cseréje.
/// A XAML-ben DynamicResource hivatkozások azonnal frissülnek.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private ResourceDictionary? _current;

    public string CurrentLanguage { get; private set; } = "hu";

    public IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new("hu", "Magyar"),
        new("en", "English"),
    ];

    public event EventHandler? LanguageChanged;

    public void SetLanguage(string code)
    {
        code = Languages.Any(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase)) ? code.ToLowerInvariant() : "hu";
        var app = Application.Current ?? throw new InvalidOperationException("Application is not initialized.");

        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/FalcoN.Toolkit;component/Resources/Strings/Strings.{code}.xaml", UriKind.Absolute),
        };

        var merged = app.Resources.MergedDictionaries;
        if (_current is not null)
        {
            merged.Remove(_current);
        }

        merged.Add(dictionary);
        _current = dictionary;
        CurrentLanguage = code;

        var culture = new CultureInfo(code == "hu" ? "hu-HU" : "en-US");
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        Log.Information("Language set to {Language}", code);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string Get(string key) => Application.Current?.TryFindResource(key) as string ?? key;

    public string Format(string key, params object?[] args)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), args);
        }
        catch (FormatException ex)
        {
            Log.Warning(ex, "Invalid format string for key {Key}", key);
            return Get(key);
        }
    }
}
