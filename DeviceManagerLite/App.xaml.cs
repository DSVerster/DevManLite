using System.Windows;
using DeviceManagerLite.Services;

namespace DeviceManagerLite;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Last-resort safety net: show a readable error instead of silently dying.
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            try
            {
                new DialogService().Error("Unexpected error", args.Exception.Message, args.Exception.ToString());
            }
            catch
            {
                // Nothing more we can do.
            }
        };

        // Theme first, window second: first run follows the Windows app theme.
        var settings = SettingsService.Load();
        bool dark = settings.Theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => ThemeService.SystemPrefersDark()
        };
        ThemeService.Apply(dark);

        var window = new MainWindow(settings);
        MainWindow = window;
        window.Show();
    }
}
