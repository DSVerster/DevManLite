using System.Windows;
using DeviceManagerLite.Views;

namespace DeviceManagerLite.Services;

public interface IDialogService
{
    bool Confirm(string title, string message, string confirmText, bool destructive = false, string? details = null);
    void Info(string title, string message);
    void Error(string title, string message, string? details = null);
}

/// <summary>Shows themed dialogs (the standard MessageBox ignores dark mode).</summary>
public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message, string confirmText, bool destructive = false, string? details = null) =>
        Show(title, message, details, confirmText, "Cancel", destructive);

    public void Info(string title, string message) =>
        Show(title, message, null, "OK", null, false);

    public void Error(string title, string message, string? details = null) =>
        Show(title, message, details, "OK", null, false);

    private static bool Show(string title, string message, string? details,
        string confirmText, string? cancelText, bool destructive)
    {
        var dialog = new DialogWindow(title, message, details, confirmText, cancelText, destructive);

        var owner = Application.Current?.MainWindow;
        if (owner is { IsVisible: true } && !ReferenceEquals(owner, dialog))
            dialog.Owner = owner;
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        return dialog.ShowDialog() == true;
    }
}
