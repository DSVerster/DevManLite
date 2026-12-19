using System.Management;
using DeviceManagerLite.Models;

namespace DeviceManagerLite.Services;

public sealed class DeviceDiscoveryService
{
    public Task<List<DeviceModel>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(() => GetDevices(cancellationToken), cancellationToken);
    }

    private static List<DeviceModel> GetDevices(CancellationToken cancellationToken)
    {
        var devices = new List<DeviceModel>();

        // Ask WMI only for the columns we use - "SELECT *" is noticeably slower.
        using var searcher = new ManagementObjectSearcher(
            "SELECT DeviceID, Name, Description, PNPClass, Manufacturer, " +
            "ConfigManagerErrorCode, Present FROM Win32_PnPEntity");

        using var results = searcher.Get();

        foreach (ManagementObject item in results)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                string id = item["DeviceID"]?.ToString() ?? "";
                if (string.IsNullOrWhiteSpace(id))
                    continue;

                // Only devices that are currently present (hides disconnected "phantom" entries).
                bool present = ToBoolean(item["Present"]);
                if (!present)
                    continue;

                string name = item["Name"]?.ToString()
                              ?? item["Description"]?.ToString()
                              ?? "Unknown device";
                string pnpClass = item["PNPClass"]?.ToString() ?? "Unknown";
                string manufacturer = item["Manufacturer"]?.ToString() ?? "Unknown";
                uint errorCode = ToUInt32(item["ConfigManagerErrorCode"]);

                var protection = DeviceSafetyPolicy.GetProtection(id, pnpClass, name);

                devices.Add(new DeviceModel
                {
                    Name = name,
                    DisplayName = name,
                    DeviceId = id,
                    DeviceClass = pnpClass,
                    Manufacturer = manufacturer,
                    Category = Categorize(id, pnpClass, name),
                    IsPresent = present,
                    IsEnabled = errorCode != 22, // 22 = CM_PROB_DISABLED
                    ConfigManagerErrorCode = errorCode,
                    IsProtected = protection.Protected,
                    ProtectionReason = protection.Reason
                });
            }
            catch (ManagementException)
            {
                // A device can disappear while WMI is enumerating it.
            }
            finally
            {
                item.Dispose();
            }
        }

        // A device instance ID identifies an individual PnP instance. Do not
        // deduplicate by friendly name: two identical monitors have different IDs.
        var uniqueDevices = devices
            .GroupBy(d => d.DeviceId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(d => d.Category)
            .ThenBy(d => d.DeviceId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Friendly monitor names are often identical. Add a stable display label
        // while retaining the original name and unique instance ID.
        int monitorNumber = 0;
        foreach (var monitor in uniqueDevices.Where(d =>
                     d.DeviceClass.Equals("MONITOR", StringComparison.OrdinalIgnoreCase)))
        {
            monitorNumber++;
            monitor.DisplayName = $"{monitor.Name} (Monitor {monitorNumber})";
        }

        return uniqueDevices;
    }

    private static uint ToUInt32(object? value)
    {
        try { return value is null ? 0 : Convert.ToUInt32(value); }
        catch { return 0; }
    }

    private static bool ToBoolean(object? value)
    {
        try { return value is not null && Convert.ToBoolean(value); }
        catch { return false; }
    }

    private static string Categorize(string id, string pnpClass, string name)
    {
        string upperId = id.ToUpperInvariant();
        string cls = pnpClass.ToUpperInvariant();
        string upperName = name.ToUpperInvariant();

        if (upperId.StartsWith("USB\\") || upperId.StartsWith("USBROOT\\") ||
            cls == "USB" || upperName.Contains("USB"))
            return "USB";

        return cls switch
        {
            "DISPLAY" => "Display",
            "NET" => "Network",
            "BLUETOOTH" => "Bluetooth",
            "MEDIA" or "AUDIOENDPOINT" => "Audio",
            "IMAGE" or "CAMERA" => "Camera",
            "PRINTER" => "Printer",
            "HIDCLASS" or "KEYBOARD" or "MOUSE" => "Input",
            "STORAGE" or "DISKDRIVE" or "SCSIADAPTER" => "Storage",
            "SYSTEM" => "System",
            "MONITOR" => "Monitor",
            "PORTS" => "Ports",
            "BATTERY" => "Battery",
            "COMPUTER" => "Computer",
            _ => "Other"
        };
    }
}
