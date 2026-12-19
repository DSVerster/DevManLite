using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using DeviceManagerLite.Services;

namespace DeviceManagerLite.Infrastructure;

/// <summary>
/// Makes the native Windows title bar follow the app theme (dark title bar in dark mode).
/// Uses DWM; silently does nothing on Windows versions that do not support it.
/// </summary>
internal static class TitleBarTheme
{
    private const int DwmUseImmersiveDarkMode = 20;       // Windows 10 20H1+ / Windows 11
    private const int DwmUseImmersiveDarkModeLegacy = 19; // early Windows 10 builds

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Apply(Window window, bool dark)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
            int value = dark ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref value, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkModeLegacy, ref value, sizeof(int));
        }
        catch
        {
            // Cosmetic only - never let this break the UI.
        }
    }

    /// <summary>Applies the current theme now and keeps the window in sync until it closes.</summary>
    public static void Attach(Window window)
    {
        window.SourceInitialized += (_, _) => Apply(window, ThemeService.IsDark);

        EventHandler handler = (_, _) => Apply(window, ThemeService.IsDark);
        ThemeService.ThemeChanged += handler;
        window.Closed += (_, _) => ThemeService.ThemeChanged -= handler;
    }
}
