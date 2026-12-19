using System.Windows;
using DeviceManagerLite.Infrastructure;

namespace DeviceManagerLite.Views;

/// <summary>Small themed replacement for MessageBox (confirmations, info and error details).</summary>
public partial class DialogWindow : Window
{
    public DialogWindow(string title, string message, string? details,
        string confirmText, string? cancelText, bool destructive)
    {
        InitializeComponent();
        TitleBarTheme.Attach(this);

        HeadingText.Text = title;
        MessageText.Text = message;

        if (!string.IsNullOrWhiteSpace(details))
        {
            DetailsBox.Text = details;
            DetailsBox.Visibility = Visibility.Visible;
        }

        ConfirmButton.Content = confirmText;
        ConfirmButton.Style = (Style)FindResource(destructive ? "DangerButton" : "PrimaryButton");

        if (cancelText is null)
        {
            // Info / error dialog: a single OK button that also handles Esc.
            CancelButton.Visibility = Visibility.Collapsed;
            CancelButton.IsCancel = false;
            ConfirmButton.IsCancel = true;
        }
        else
        {
            CancelButton.Content = cancelText;
        }
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
