using System.Windows;
using FalcoN.Toolkit.Views.Dialogs;
using Microsoft.Win32;
using Serilog;

namespace FalcoN.Toolkit.Services;

public interface IDialogService
{
    bool Confirm(string title, string message, string confirmText, string cancelText);

    string? PickFolder(string title, string? initialDirectory);
}

public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message, string confirmText, string cancelText)
    {
        var dialog = new ConfirmDialog(title, message, confirmText, cancelText)
        {
            Owner = Application.Current?.MainWindow,
        };

        var result = dialog.ShowDialog() == true;
        Log.Information("Confirmation '{Title}' answered: {Result}", title, result);
        return result;
    }

    public string? PickFolder(string title, string? initialDirectory)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        var owner = Application.Current?.MainWindow;
        var ok = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return ok == true ? dialog.FolderName : null;
    }
}
