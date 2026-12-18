using System.Windows.Input;
using Serilog;

namespace FalcoN.Toolkit.Helpers;

/// <summary>
/// Aszinkron ICommand: futás közben letiltja önmagát, a kivételeket naplózza.
/// </summary>
public sealed class AsyncRelayCommand : ObservableObject, ICommand
{
    private readonly Func<CancellationToken, Task> _execute;
    private readonly Func<bool>? _canExecute;
    private CancellationTokenSource? _cts;
    private bool _isRunning;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute)
    {
    }

    public AsyncRelayCommand(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => !IsRunning && (_canExecute?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        // async void csak itt, az ICommand határán; minden kivétel elkapva.
        await ExecuteAsync();
    }

    public async Task ExecuteAsync()
    {
        if (IsRunning)
        {
            return;
        }

        IsRunning = true;
        _cts = new CancellationTokenSource();
        try
        {
            await _execute(_cts.Token);
        }
        catch (OperationCanceledException)
        {
            Log.Debug("Command cancelled");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unhandled exception in async command");
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            IsRunning = false;
        }
    }

    public void Cancel() => _cts?.Cancel();
}
