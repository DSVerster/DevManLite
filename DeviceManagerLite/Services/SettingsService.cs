using System.IO;
using System.Text.Json;

namespace DeviceManagerLite.Services;

/// <summary>User preferences persisted between runs.</summary>
public sealed class AppSettings
{
    /// <summary>"Light", "Dark" or null (= follow the Windows app theme on first run).</summary>
    public string? Theme { get; set; }

    public bool ShowProtectedDevices { get; set; }
}

/// <summary>Reads/writes %LOCALAPPDATA%\DeviceManagerLite\settings.json. Never throws.</summary>
public static class SettingsService
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DeviceManagerLite");

    public static string FilePath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // Corrupt or unreadable file: fall back to defaults.
        }

        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(FilePath,
                JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Preferences are a convenience - never crash because they could not be saved.
        }
    }
}
