namespace DeviceManagerLite.Services;

public static class DeviceSafetyPolicy
{
    // Conservative deny-list. These checks intentionally err on the side of
    // preventing a disable request; administrators can still use Device Manager.
    public static (bool Protected, string Reason) GetProtection(
        string deviceId, string pnpClass, string name)
    {
        string id = deviceId.ToUpperInvariant();
        string cls = pnpClass.ToUpperInvariant();
        string n = name.ToUpperInvariant();

        if (cls is "KEYBOARD" or "MOUSE" or "HIDCLASS")
            return (true, "Input device: disabling it may remove keyboard/mouse control.");

        if (cls is "DISKDRIVE" or "SCSIADAPTER" or "STORAGE" ||
            n.Contains("NVME") || n.Contains("BOOT") || n.Contains("STORAGE CONTROLLER"))
            return (true, "Storage device/controller: disabling it may make data or Windows inaccessible.");

        if (cls == "DISPLAY" || cls == "MONITOR" ||
            n.Contains("DISPLAY ADAPTER") || n.Contains("GRAPHICS"))
            return (true, "Display hardware: disabling it may blank the screen.");

        if (cls == "COMPUTER" || cls == "SYSTEM" ||
            id.StartsWith("ACPI\\") || id.StartsWith("ROOT\\"))
            return (true, "System/root device: disabling it may destabilize Windows.");

        if (cls == "NET")
            return (true, "Network adapter: disabling it may disconnect network access.");

        if (cls.Contains("USB") || n.Contains("USB ROOT HUB") ||
            n.Contains("USB HUB") || n.Contains("HOST CONTROLLER"))
            return (true, "USB hub/controller: disabling it may disconnect multiple devices.");

        return (false, "");
    }
}
