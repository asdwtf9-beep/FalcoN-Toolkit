using System.Collections.ObjectModel;
using System.Windows;
using FalcoN.Toolkit.Helpers;
using FalcoN.Toolkit.Models;
using Serilog;
using Serilog.Events;

namespace FalcoN.Toolkit.Services;

public interface INotificationService
{
    ObservableCollection<NotificationItem> Items { get; }

    NotificationItem? Latest { get; }

    string StatusText { get; }

    void Notify(string message, NotificationLevel level = NotificationLevel.Info);

    void SetStatus(string text);

    void Clear();
}

/// <summary>
/// Állapotsor szöveg és értesítési előzmények. Szálbiztos: a UI szálra továbbít.
/// </summary>
public sealed class NotificationService : ObservableObject, INotificationService
{
    private const int MaxItems = 50;
    private NotificationItem? _latest;
    private string _statusText = string.Empty;

    public ObservableCollection<NotificationItem> Items { get; } = [];

    public NotificationItem? Latest
    {
        get => _latest;
        private set => SetProperty(ref _latest, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public int Count => Items.Count;

    public void Notify(string message, NotificationLevel level = NotificationLevel.Info)
    {
        var logLevel = level switch
        {
            NotificationLevel.Error => LogEventLevel.Error,
            NotificationLevel.Warning => LogEventLevel.Warning,
            _ => LogEventLevel.Information,
        };
        Log.Write(logLevel, "[Notification] {Message}", message);

        RunOnUi(() =>
        {
            var item = new NotificationItem(message, level, DateTimeOffset.Now);
            Items.Insert(0, item);
            while (Items.Count > MaxItems)
            {
                Items.RemoveAt(Items.Count - 1);
            }

            Latest = item;
            OnPropertyChanged(nameof(Count));
        });
    }

    public void SetStatus(string text) => RunOnUi(() => StatusText = text);

    public void Clear() => RunOnUi(() =>
    {
        Items.Clear();
        Latest = null;
        OnPropertyChanged(nameof(Count));
    });

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }
}
