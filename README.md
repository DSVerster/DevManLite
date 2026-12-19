# Device Manager Lite

A lightweight Windows desktop utility for viewing connected Plug and Play (PnP) devices and
**enabling or disabling them** — one device at a time, or a whole category at once.

Built with **WPF on .NET 10**, no third-party UI or MVVM libraries. It asks Windows for the device
list through WMI and performs enable/disable through Windows' own `pnputil.exe`.

---

## Contents

1. [What the app looks like](#what-the-app-looks-like)
2. [Features](#features)
3. [Requirements](#requirements)
4. [Get it running](#get-it-running)
5. [Using the app](#using-the-app)
6. [Project structure](#project-structure)
7. [How it works](#how-it-works)
8. [The safety policy (protected devices)](#the-safety-policy-protected-devices)
9. [Changing things](#changing-things)
10. [Working on several computers](#working-on-several-computers)
11. [Troubleshooting](#troubleshooting)
12. [Releasing](#releasing)
13. [Limitations](#limitations)

---

## What the app looks like

The window has a header (theme toggle, Refresh), four summary tiles, a toolbar (search, status
filter, "Show protected", Expand/Collapse all), the device list, and a status bar.

The list is grouped by category. Each category is a header row followed by its devices:

```
| ▾ USB   (3 devices · 2 enabled)                                  Disable all  [ switch ] |
| Device name  [Protected] | Manufacturer | Class | Status chip              [ switch ]     |
| \\?\ device instance ID  ·  reason it is protected (if any)                              |
| Device name              | Manufacturer | Class | Status chip              [ switch ]     |
| \\?\ device instance ID                                                                   |
| ▾ Bluetooth   (2 devices · 2 enabled)                            Disable all  [ switch ] |
| ...                                                                                     |
```

* **Category switch** — enables/disables every eligible device in that category.
  Fully on = all enabled, fully off = all disabled, half-way = mixed (clicking a mixed switch enables all).
* **Device switch** — enables/disables that one device.
* Click the category name/arrow to collapse or expand it.

## Features

* Lists currently **present** PnP devices (disconnected "phantom" entries are hidden).
* Deduplicates by **device instance ID**, never by name — two identical devices stay separate.
  Identical monitors are labelled *Monitor 1 / Monitor 2*.
* Per-device and per-category enable/disable with confirmation before anything is disabled.
* **Live monitoring**: the list refreshes by itself when a device is plugged in or removed.
* Search (name, manufacturer, class, category or device ID) and an All / Enabled / Disabled filter.
* **Protected devices** (keyboards, disks, display, network, USB hubs, system devices …) are hidden by
  default. When shown they carry a *Protected* badge, can be enabled/disabled like any other device, and
  show an extra warning before being disabled. See [the safety policy](#the-safety-policy-protected-devices).
* **Light and dark mode** that actually re-colours every control, dialog and scrollbar, plus a dark
  Windows title bar. First run follows your Windows app-mode setting; your choice is remembered.
* Themed confirmation / error dialogs (not the standard grey `MessageBox`).
* Reports pnputil's "restart required" result (exit code 3010) instead of calling it a failure.

## Requirements

| Need | Details |
|---|---|
| OS | Windows 10 version 2004 or later (Windows 11 recommended) |
| SDK (to build) | **.NET 10 SDK** |
| IDE (optional) | Visual Studio 2026 with the **.NET desktop development** workload — or just the `dotnet` CLI |
| Privileges | **Administrator.** The app manifest requests elevation, and `pnputil` needs it. |

Check your SDK with `dotnet --list-sdks` (you need a `10.x` entry).

## Get it running

```powershell
git clone <your-repo-url>
cd DeviceManagerLite            # the folder containing DeviceManagerLite.sln
dotnet restore
dotnet build .\DeviceManagerLite.sln
dotnet run --project .\DeviceManagerLite\DeviceManagerLite.csproj
```

**Because the app requires administrator rights, the process that launches it must be elevated:**

* **Command line:** open PowerShell / Windows Terminal with *Run as administrator* first.
* **Visual Studio:** start Visual Studio itself with *Run as administrator*, otherwise debugging fails
  with "The requested operation requires elevation".
* **Double-clicking the built `.exe`:** Windows shows the UAC prompt automatically.

In Visual Studio: open `DeviceManagerLite.sln`, set `DeviceManagerLite` as the startup project, use
**Debug | Any CPU** while developing and **Release | Any CPU** for an optimised build.

Built files appear in `DeviceManagerLite\bin\<Debug|Release>\net10.0-windows\`.

## Using the app

| Control | What it does |
|---|---|
| **Search box** | Filters live by name, manufacturer, class, category or instance ID. |
| **All / Enabled / Disabled** | Show every device, only enabled ones, or only disabled ones. |
| **Show protected** | Reveals protected devices. They keep their *Protected* badge and warn before being disabled. |
| **Collapse all / Expand all** | Folds every category header. |
| **Refresh** | Re-scans immediately (the list also updates automatically). |
| **Sun / moon button** | Switches light ↔ dark mode (remembered). |
| **Device switch** | Enable (on) / disable (off) one device. Disabling asks for confirmation. |
| **Category switch** | Enable/disable all eligible devices in that category (always asks first). |
| **Status chip** | Green *Enabled*, red *Disabled*, amber *Working…* while pnputil runs. |
| **Status bar** | Result of the last action, or a summary of what is shown. A pulsing dot means work is in progress. |

If any operation fails, a dialog lists which devices failed and pnputil's output.

## Project structure

```
DeviceManagerLite/                         <- repository root
├─ DeviceManagerLite.sln
├─ README.md
├─ publish.ps1                             <- builds a release zip (see "Releasing")
├─ .gitignore  .gitattributes
└─ DeviceManagerLite/                      <- the WPF project
   ├─ DeviceManagerLite.csproj             target framework, packages, version
   ├─ app.manifest                         requests administrator + per-monitor DPI
   ├─ App.xaml / App.xaml.cs               startup: loads settings, picks theme, opens the window
   ├─ MainWindow.xaml / .xaml.cs           the main screen (layout + row templates)
   ├─ Themes/
   │  ├─ Light.xaml                        light colour palette
   │  ├─ Dark.xaml                         dark colour palette (same keys as Light)
   │  └─ Controls.xaml                     styles/templates: buttons, switch, inputs, scrollbar, list, tooltip
   ├─ Controls/
   │  └─ SwitchToggle.cs                   on / off / mixed switch control
   ├─ Views/
   │  └─ DialogWindow.xaml / .xaml.cs      themed confirm / info / error dialog
   ├─ Models/
   │  ├─ DeviceModel.cs                    one device + its display state
   │  └─ CategoryRow.cs                    a category header row + its "toggle all" state
   ├─ ViewModels/
   │  └─ MainViewModel.cs                  all screen logic: scan, filter, group, enable/disable
   ├─ Services/
   │  ├─ DeviceDiscoveryService.cs         lists present devices via WMI, assigns categories
   │  ├─ DeviceControlService.cs           enable/disable by running pnputil.exe
   │  ├─ DeviceMonitorService.cs           WMI watcher: device plugged in / removed
   │  ├─ DeviceSafetyPolicy.cs             which devices are protected, and why
   │  ├─ ThemeService.cs                   swaps Light/Dark at runtime
   │  ├─ SettingsService.cs                saves theme + "show protected" to a JSON file
   │  └─ DialogService.cs                  lets the view model open dialogs
   ├─ Infrastructure/
   │  ├─ ObservableObject.cs               INotifyPropertyChanged base class
   │  ├─ RelayCommand.cs                   RelayCommand + AsyncRelayCommand
   │  ├─ Converters.cs                     RadioButton ↔ string converter (the filter)
   │  └─ TitleBarTheme.cs                  dark/light native title bar
   └─ Properties/launchSettings.json
```

`bin/`, `obj/` and `.vs/` are generated and git-ignored; never edit them.

## How it works

1. **Startup** (`App.xaml.cs`): load `settings.json`, choose the theme (saved choice, otherwise the
   Windows app mode), apply it, then open `MainWindow`. The theme is applied *before* the window
   exists, so there is no flash of the wrong colours.
2. **Scan** (`DeviceDiscoveryService`): queries WMI `Win32_PnPEntity` for the columns it needs, keeps
   devices where `Present` is true, treats `ConfigManagerErrorCode == 22` as *disabled*, assigns each
   device a category from its class / ID / name, and asks `DeviceSafetyPolicy` whether it is protected.
3. **View model** (`MainViewModel`): merges the scan into existing `DeviceModel` objects (so rows keep
   their identity), applies search / filter / protected-visibility, groups by category, and builds
   **one flat list** of `CategoryRow` and `DeviceModel` items. A flat list virtualises, which keeps
   scrolling smooth. Updates are applied as minimal insert/move/remove operations so your scroll
   position survives a refresh.
4. **View** (`MainWindow.xaml`): a `ListBox` with two `DataTemplate`s — one per item type — draws the
   category header rows and the two-line device rows.
5. **Enable/disable** (`DeviceControlService`): runs `pnputil /enable-device <id>` or
   `/disable-device <id>` with `ProcessStartInfo.ArgumentList` (no shell, no string concatenation).
   Exit code `0` = success, `3010` = success but restart needed, anything else = failure.
   Afterwards the view model waits 500 ms and rescans so the UI shows the real state.
6. **Live updates** (`DeviceMonitorService`): a WMI event watcher raises *device changed*; the view
   model debounces it (900 ms) and rescans. Auto-rescans pause while an operation is running.
7. **Theming**: every colour in the UI is a `DynamicResource` key defined in `Light.xaml` and
   `Dark.xaml`. `ThemeService` replaces `MergedDictionaries[0]` of the application, and every control
   updates immediately. Controls are fully re-templated in `Controls.xaml` because WPF's default
   templates hard-code Windows system colours — the reason plain WPF dark modes look broken.
8. **Switches never lie**: `SwitchToggle` ignores the click itself and only reflects the view-model
   state. If you cancel a confirmation, nothing changes and the switch stays where it was.

## The safety policy (protected devices)

`Services/DeviceSafetyPolicy.cs` is a deliberately conservative deny-list. A device is **protected** if:

| Matches | Reason shown |
|---|---|
| Class Keyboard / Mouse / HIDClass | Input device |
| Class DiskDrive / SCSIAdapter / Storage, or name contains NVMe / Boot / Storage controller | Storage |
| Class Display / Monitor, or name contains Display adapter / Graphics | Display hardware |
| Class Computer / System, or ID starts with `ACPI\` or `ROOT\` | System / root device |
| Class Net | Network adapter |
| Class contains USB, or name contains USB root hub / USB hub / Host controller | USB hub / controller |

Protected devices are hidden by default. **Show protected** reveals them. "Protected" is a permanent
marking, not a lock: they can be enabled and disabled like any other device, but disabling one shows the
reason and a stronger *"Disable anyway"* confirmation. Category switches only touch devices that are
currently visible, so protected devices are included in a category-wide action only while
**Show protected** is on (the dialog then says how many protected devices are in the batch).

> Note: because the USB rule also matches the `USB` device class, most USB entries are protected
> too. If you want individual USB peripherals to be switchable, narrow that rule (see below).

## Changing things

**Colours / look.** Edit `Themes/Light.xaml` and `Themes/Dark.xaml`. Keep both files' keys identical.
Shapes, spacing, fonts and hover/animation behaviour live in `Themes/Controls.xaml`.

**Row layout.** `MainWindow.xaml`, the two `DataTemplate`s inside `ListBox.Resources`. The device
row column widths (manufacturer 190, class 110, status 100) are in the `ColumnDefinitions`.

**Add or reorder categories.**
* Mapping from Windows device class → category: `Categorize(...)` in `DeviceDiscoveryService.cs`.
* Display order: the `CategoryOrder` array at the top of `MainViewModel.cs`.

**Change what is flagged as protected.** Edit `DeviceSafetyPolicy.GetProtection(...)`. Return `(true, "reason")`
to flag it (badge, hidden by default, extra warning), `(false, "")` for a normal device. Be careful: disabling the wrong device can lock you out of input,
storage or the display.

**Timing.** Debounce for live updates: `Interval` of `_refreshTimer` in `MainViewModel`'s constructor
(900 ms). Delay before re-reading state after a change: `Task.Delay(500)` in `ApplyAsync`.

**Saved preferences.** `%LOCALAPPDATA%\DeviceManagerLite\settings.json` holds the theme
(`"Light"`/`"Dark"`) and the *Show protected* choice. Delete the file to reset to defaults.

**Version number.** `<Version>` in `DeviceManagerLite.csproj` (or pass `-Version` to `publish.ps1`).

## Working on several computers

Everything needed to build is tracked in git: the solution, project, all `.cs` / `.xaml` files, the
manifest, `launchSettings.json`, this README and `publish.ps1`. Only generated or machine-local files
are ignored (`bin/`, `obj/`, `.vs/`, `*.user`, `artifacts/`, logs).

On a new computer:

```powershell
git clone <your-repo-url>
cd DeviceManagerLite
dotnet restore
dotnet build
```

Each machine needs the .NET 10 SDK and internet access for the first NuGet restore.

If `bin/`, `obj/` or `.vs/` were committed earlier (before the ignore file existed), stop tracking them:

```powershell
git rm -r --cached DeviceManagerLite/bin DeviceManagerLite/obj .vs
git commit -m "Stop tracking build output"
```

`.gitattributes` normalises line endings so you will not get whole-file diffs when switching between machines.

## Troubleshooting

| Symptom | Cause / fix |
|---|---|
| "The requested operation requires elevation" when debugging | Start Visual Studio as administrator. |
| `CS0103` *'File'/'Path'/'Directory' does not exist* | A file is missing `using System.IO;` (WPF projects don't import it automatically). |
| `dotnet build`: *The current .NET SDK does not support targeting .NET 10* | Install the .NET 10 SDK (`dotnet --list-sdks`). |
| NuGet restore fails | Check your internet / proxy; the only package is `System.Management`. |
| A device's switch is greyed out | It is busy (an enable/disable is still running). |
| Disable/enable fails | The device is in use, controlled by a parent device, or cannot be switched. The dialog shows pnputil's output. |
| "Restart required" | Normal for some drivers. The change completes after a reboot. |
| Title bar stays light after switching to dark | Cosmetic Windows quirk; click another window and back, or restart. |
| Icons show as empty squares | Needs *Segoe Fluent Icons* (Windows 11) or *Segoe MDL2 Assets* (Windows 10) — both ship with Windows. |
| Live updates stop | WMI event monitoring failed; the status bar says so. **Refresh** still works. |

## Releasing

When the app is finished, use the included script. From the repo root, in PowerShell:

```powershell
# Small download; the user needs the ".NET Desktop Runtime 10" installed
.\publish.ps1 -Version 1.0.0

# Large download; works on a PC with nothing installed
.\publish.ps1 -Version 1.0.0 -SelfContained
```

It produces, in `artifacts\` (git-ignored):

* `DeviceManagerLite-v1.0.0-win-x64-<mode>.zip` — a single `DeviceManagerLite.exe`
* the matching `.zip.sha256` checksum

**Which one to ship?** Framework-dependent is tiny, but users must install the .NET 10 Desktop
Runtime. Self-contained is much larger but "just works". Offering both is common.

**Publish on GitHub** (recommended):

```powershell
git tag v1.0.0
git push origin v1.0.0
# then on GitHub: Releases > Draft a new release > choose tag v1.0.0 > attach the .zip and .sha256
# or, with the GitHub CLI:
gh release create v1.0.0 .\artifacts\*.zip .\artifacts\*.sha256 --title "v1.0.0" --notes "First release"
```

Per-release checklist:

1. Update the version (`-Version`) and test the **Release** build on a clean PC as a normal user (UAC prompt appears).
2. Run `publish.ps1`, unzip the result somewhere else and launch the exe once.
3. Tag the commit, upload the zip + checksum, write short release notes.

Notes:

* **SmartScreen:** an unsigned exe triggers "Windows protected your PC" until it builds reputation.
  A code-signing certificate removes this; it is optional for hobby distribution.
* **Trimming is not supported for WPF**, so the script does not use it.
* Later options if you want them: an installer (Inno Setup or MSIX), `winget` submission, or a GitHub
  Actions workflow that runs `publish.ps1` whenever you push a tag.

## Limitations

* Windows exposes PnP devices and controllers, not individual physical sockets. HDMI / DisplayPort
  ports show up as monitors / display adapters; USB sockets as hubs/controllers or the attached device.
* "Monitor 1 / 2" labels are assigned by this app and may not match Windows' display numbering.
* The protected-device rules are conservative warnings; they cannot know every vendor-specific dependency.
* Some devices cannot be disabled by `pnputil`, need a restart, or are controlled by a parent device.
* Disabled state is detected from `Win32_PnPEntity.ConfigManagerErrorCode == 22`.
* This is a local administrative tool. Use it only on computers you administer.
