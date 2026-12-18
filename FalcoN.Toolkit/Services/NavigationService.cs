using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using FalcoN.Toolkit.ViewModels;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface INavigationService
{
    PageKey CurrentPage { get; }

    PageViewModelBase? CurrentViewModel { get; }

    event EventHandler<PageKey>? Navigated;

    void Navigate(PageKey page);
}

/// <summary>
/// Oldalak közti navigáció. A ViewModelek egyszer jönnek létre és megmaradnak (állapotmegőrzés).
/// </summary>
public sealed class NavigationService : ObservableObject, INavigationService
{
    private readonly Func<PageKey, PageViewModelBase> _factory;
    private readonly Dictionary<PageKey, PageViewModelBase> _cache = [];
    private PageViewModelBase? _currentViewModel;
    private PageKey _currentPage;

    public NavigationService(Func<PageKey, PageViewModelBase> factory)
    {
        _factory = factory;
    }

    public event EventHandler<PageKey>? Navigated;

    public PageKey CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public PageViewModelBase? CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public void Navigate(PageKey page)
    {
        if (CurrentViewModel is not null && CurrentPage == page)
        {
            return;
        }

        try
        {
            if (!_cache.TryGetValue(page, out var target))
            {
                target = _factory(page);
                _cache[page] = target;
            }

            CurrentViewModel?.OnNavigatedFrom();
            CurrentPage = page;
            CurrentViewModel = target;
            target.OnNavigatedTo();
            Log.Debug("Navigated to {Page}", page);
            Navigated?.Invoke(this, page);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Navigation to {Page} failed", page);
        }
    }
}
