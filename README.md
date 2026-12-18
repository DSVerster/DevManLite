# Device Manager Lite

A small WPF/.NET 10 Windows desktop utility for viewing connected Plug and Play devices and requesting enable/disable operations through Windows `pnputil.exe`.

## Requirements

- Windows 10 version 2004 or later (Windows 11 recommended)
- .NET 10 SDK
- Visual Studio 2026 with the **.NET desktop development** workload, or the .NET CLI
- Administrator access (the application manifest requests elevation)

## Run

From this directory:

```powershell
dotnet restore
dotnet build .\DeviceManagerLite.sln
dotnet run --project .\DeviceManagerLite\DeviceManagerLite.csproj
```

In Visual Studio, set `DeviceManagerLite` as the startup project. Use **Debug | Any CPU** while developing and **Release | Any CPU** for an optimized build.

## Features

- Lists currently present Plug and Play devices; disconnected/phantom entries are hidden.
- Removes duplicate WMI records by device instance ID, not by display name.
- Keeps separate devices with identical names. Identical monitors receive a simple Monitor 1 / Monitor 2 label; the device instance ID remains available in the list.
- Hides protected devices by default. Use **Show protected** to reveal them; revealing a device does not remove its protection from disable operations.
- Supports individual and category-wide enable/disable.
- Refreshes after device changes and device operations.
- Includes a simple light/dark mode toggle.

## Important limitations

- Windows exposes Plug and Play devices and controllers, not a universal list of individually switchable physical sockets. HDMI/DisplayPort connectors are generally represented by monitors/display adapters. USB sockets are generally managed through their hub/controller or attached device.
- Monitor numbering is a stable label assigned by this application from the device instance IDs. It is not guaranteed to match Windows' display arrangement numbering.
- Category-wide operations skip protected devices when disabling. The safety rules are conservative but cannot identify every vendor-specific dependency.
- Some devices cannot be disabled by `pnputil`, may require a restart, or may be controlled by a parent device.
- `Win32_PnPEntity.ConfigManagerErrorCode == 22` is used as the disabled-state indicator.
- This is a local administrative utility. Use it only on computers you administer.

## Implementation

- WPF with a small MVVM implementation; no third-party UI or MVVM dependencies.
- `System.Management` is used for WMI enumeration and device-change events.
- `pnputil.exe` is invoked directly using `ProcessStartInfo.ArgumentList`.

## GitHub

The repository includes a `.gitignore` for Visual Studio, .NET build output, NuGet packages, and local IDE files. Commit the solution and source files; do not commit `bin`, `obj`, or `.vs`.
