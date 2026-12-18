using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;

namespace FalcoN.Toolkit.ViewModels;

/// <summary>
/// Minden modul-oldal ViewModel alaposztálya.
/// </summary>
public abstract class PageViewModelBase : ObservableObject
{
    public abstract PageKey Page { get; }

    public virtual void OnNavigatedTo()
    {
    }

    public virtual void OnNavigatedFrom()
    {
    }
}

/// <summary>
/// Fejlesztés alatt álló modulok közös alapja: nincs működő művelet, csak a tervezett funkciók listája (XAML-ben).
/// </summary>
public abstract class UnderDevelopmentPageViewModel : PageViewModelBase
{
    public bool IsUnderDevelopment => true;
}
