using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.Services;

namespace FalcoN.Toolkit.ViewModels;

public sealed class NavigationItem : ObservableObject
{
    private string _title = string.Empty;

    public NavigationItem(PageKey key, string titleKey, string glyph, bool isUnderDevelopment)
    {
        Key = key;
        TitleKey = titleKey;
        Glyph = glyph;
        IsUnderDevelopment = isUnderDevelopment;
    }

    public PageKey Key { get; }

    public string TitleKey { get; }

    /// <summary>Segoe Fluent Icons / Segoe MDL2 Assets karakter.</summary>
    public string Glyph { get; }

    public bool IsUnderDevelopment { get; }

    public string Title
    {
        get => _title;
        private set => SetProperty(ref _title, value);
    }

    public void RefreshTitle(ILocalizationService loc) => Title = loc.Get(TitleKey);
}
