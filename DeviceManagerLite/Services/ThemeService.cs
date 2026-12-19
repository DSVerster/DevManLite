using System.Windows;
using Microsoft.Win32;

namespace DeviceManagerLite.Services;

/// <summary>
/// Switches the whole app between the Light and Dark resource dictionaries at runtime.
/// Contract: MergedDictionaries[0] in App.xaml is always the colour theme.
/// </summary>
public static class ThemeService
{
    private const string AssemblyName = "DeviceManagerLite";

    public static bool IsDark { get; private set; }

    public static event EventHandler? ThemeChanged;

    /// <summary>Reads the Windows "Choose your default app mode" setting.</summary>
    public static bool SystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return false;
        }
    }

    public static void Apply(bool dark)
    {
        var dictionary = new ResourceDictionary
        {
            Source = new Uri(
                $"pack://application:,,,/{AssemblyName};component/Themes/{(dark ? "Dark" : "Light")}.xaml",
                UriKind.Absolute)
        };

        var merged = Application.Current.Resources.MergedDictionaries;
        if (merged.Count > 0)
            merged[0] = dictionary;
        else
            merged.Add(dictionary);

        IsDark = dark;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }
}
