using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using DeviceManagerLite.Infrastructure;
using DeviceManagerLite.Models;
using DeviceManagerLite.Services;

namespace DeviceManagerLite.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    // Display order of the category sections. Unknown categories go last.
    private static readonly string[] CategoryOrder =
    {
        "USB", "Display", "Monitor", "Network", "Bluetooth", "Audio", "Input", "Camera",
        "Printer", "Storage", "System", "Ports", "Battery", "Computer", "Other"
    };

    private readonly DeviceDiscoveryService _discovery = new();
    private readonly DeviceControlService _control = new();
    private readonly DeviceMonitorService _monitor = new();
    private readonly IDialogService _dialogs;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _refreshTimer;

    private readonly Dictionary<string, DeviceModel> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CategoryRow> _headers = new(StringComparer.OrdinalIgnoreCase);
    private List<DeviceModel> _all = new();

    private bool _isRefreshing;
    private bool _refreshPending;
    private int _operations;
    private bool _suppressRebuild;
    private int _visibleCount;

    private string _searchText = "";
    private string _statusFilter = "All";
    private string _statusMessage = "Starting device discovery\u2026";
    private bool _showProtectedDevices;

    /// <summary>
    /// One flat list holding CategoryRow and DeviceModel items. The view picks a template per type.
    /// A flat list lets WPF virtualise it, which keeps scrolling smooth even with hundreds of devices.
    /// </summary>
    public ObservableCollection<object> Rows { get; } = new();

    public ICommand RefreshCommand { get; }
    public ICommand ToggleDeviceCommand { get; }
    public ICommand ToggleCategoryCommand { get; }
    public ICommand ToggleProtectedCommand { get; }
    public ICommand ToggleThemeCommand { get; }
    public ICommand ToggleExpandAllCommand { get; }

    public MainViewModel(IDialogService dialogs, AppSettings settings)
    {
        _dialogs = dialogs;
        _settings = settings;
        _showProtectedDevices = settings.ShowProtectedDevices;

        RefreshCommand = new AsyncRelayCommand(_ => RefreshAsync(),
            _ => !_isRefreshing && _operations == 0, OnCommandError);
        ToggleDeviceCommand = new AsyncRelayCommand(p => ToggleDeviceAsync(p as DeviceModel),
            null, OnCommandError);
        ToggleCategoryCommand = new AsyncRelayCommand(p => ToggleCategoryAsync(p as CategoryRow),
            null, OnCommandError);
        ToggleProtectedCommand = new RelayCommand(_ => ShowProtectedDevices = !ShowProtectedDevices);
        ToggleThemeCommand = new RelayCommand(_ => ToggleTheme());
        ToggleExpandAllCommand = new RelayCommand(_ => ToggleExpandAll());

        ThemeService.ThemeChanged += OnThemeChanged;

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _refreshTimer.Tick += async (_, _) =>
        {
            _refreshTimer.Stop();
            if (_operations == 0)
                await RefreshAsync();
        };

        _monitor.DevicesChanged += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                // Debounce: a single plug-in raises several events.
                _refreshTimer.Stop();
                _refreshTimer.Start();
            }));

        try
        {
            _monitor.Start();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Live device monitoring unavailable: {ex.Message}";
        }

        _ = RefreshAsync();
    }

    // ------------------------------------------------------------------
    // Bindable state
    // ------------------------------------------------------------------

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!Set(ref _searchText, value)) return;
            RebuildRows();
            if (!IsWorking) UpdateSummaryStatus();
        }
    }

    /// <summary>"All", "Enabled" or "Disabled".</summary>
    public string StatusFilter
    {
        get => _statusFilter;
        set
        {
            if (!Set(ref _statusFilter, value)) return;
            RebuildRows();
            if (!IsWorking) UpdateSummaryStatus();
        }
    }

    public bool ShowProtectedDevices
    {
        get => _showProtectedDevices;
        set
        {
            if (!Set(ref _showProtectedDevices, value)) return;
            _settings.ShowProtectedDevices = value;
            SettingsService.Save(_settings);
            RebuildRows();
            if (!IsWorking) UpdateSummaryStatus();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public bool IsWorking => _isRefreshing || _operations > 0;

    public bool HasNoResults => Rows.Count == 0;

    public string EmptyText => _isRefreshing && _all.Count == 0
        ? "Scanning devices\u2026"
        : "No devices match your search or filters.";

    public string ExpandAllText => _headers.Values.Any(h => !h.IsExpanded) ? "Expand all" : "Collapse all";

    public bool IsDarkMode => ThemeService.IsDark;
    public string ThemeGlyph => ThemeService.IsDark ? "\uE706" : "\uE708"; // sun : moon
    public string ThemeToolTip => ThemeService.IsDark ? "Switch to light mode" : "Switch to dark mode";

    public int TotalCount => _all.Count;
    public int EnabledCount => _all.Count(d => d.IsEnabled);
    public int DisabledCount => _all.Count(d => !d.IsEnabled);
    public int ProtectedCount => _all.Count(d => d.IsProtected);

    // ------------------------------------------------------------------
    // Scanning
    // ------------------------------------------------------------------

    public async Task RefreshAsync()
    {
        if (_isRefreshing)
        {
            _refreshPending = true; // run once more when the current scan finishes
            return;
        }

        _isRefreshing = true;
        NotifyWorkingChanged();

        try
        {
            do
            {
                _refreshPending = false;
                StatusMessage = "Scanning Plug and Play devices\u2026";

                var discovered = await _discovery.GetDevicesAsync();
                MergeDevices(discovered);
                RebuildRows();
            }
            while (_refreshPending);

            UpdateSummaryStatus();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Device scan failed: {ex.Message}";
        }
        finally
        {
            _isRefreshing = false;
            NotifyWorkingChanged();
        }
    }

    /// <summary>Reuses existing DeviceModel objects so rows keep their identity (no flicker, no lost scroll).</summary>
    private void MergeDevices(List<DeviceModel> discovered)
    {
        var next = new List<DeviceModel>(discovered.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var fresh in discovered)
        {
            seen.Add(fresh.DeviceId);

            if (_byId.TryGetValue(fresh.DeviceId, out var existing))
            {
                existing.IsEnabled = fresh.IsEnabled;
                existing.IsPresent = fresh.IsPresent;
                existing.DisplayName = fresh.DisplayName;
                existing.ConfigManagerErrorCode = fresh.ConfigManagerErrorCode;
                next.Add(existing);
            }
            else
            {
                _byId[fresh.DeviceId] = fresh;
                next.Add(fresh);
            }
        }

        foreach (var gone in _byId.Keys.Where(k => !seen.Contains(k)).ToList())
            _byId.Remove(gone);

        _all = next;
    }

    // ------------------------------------------------------------------
    // Building the visible list
    // ------------------------------------------------------------------

    private bool Matches(DeviceModel d, string search)
    {
        if (!d.IsPresent) return false;
        if (!ShowProtectedDevices && d.IsProtected) return false;
        if (StatusFilter == "Enabled" && !d.IsEnabled) return false;
        if (StatusFilter == "Disabled" && d.IsEnabled) return false;

        if (search.Length == 0) return true;

        return d.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
            || d.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
            || d.Manufacturer.Contains(search, StringComparison.OrdinalIgnoreCase)
            || d.DeviceId.Contains(search, StringComparison.OrdinalIgnoreCase)
            || d.DeviceClass.Contains(search, StringComparison.OrdinalIgnoreCase)
            || d.Category.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private static int CategoryIndex(string name)
    {
        int index = Array.FindIndex(CategoryOrder, c => c.Equals(name, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? int.MaxValue : index;
    }

    private CategoryRow GetHeader(string category)
    {
        if (_headers.TryGetValue(category, out var header))
            return header;

        header = new CategoryRow(category);
        header.ExpandedChanged += OnHeaderExpandedChanged;
        _headers[category] = header;
        return header;
    }

    private void RebuildRows()
    {
        string search = SearchText.Trim();
        var visible = _all.Where(d => Matches(d, search)).ToList();
        _visibleCount = visible.Count;

        var target = new List<object>(visible.Count + 16);

        foreach (var group in visible
                     .GroupBy(d => d.Category)
                     .OrderBy(g => CategoryIndex(g.Key))
                     .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var devices = group
                .OrderBy(d => d.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            var header = GetHeader(group.Key);
            header.Update(devices);

            target.Add(header);
            if (header.IsExpanded)
                target.AddRange(devices);
        }

        SyncRows(target);
        NotifyListChanged();
    }

    /// <summary>
    /// Makes Rows equal to <paramref name="target"/> using the fewest collection operations,
    /// so the ListBox keeps its scroll position when a device appears or disappears.
    /// </summary>
    private void SyncRows(List<object> target)
    {
        for (int i = 0; i < target.Count; i++)
        {
            if (i < Rows.Count && ReferenceEquals(Rows[i], target[i]))
                continue;

            int existing = -1;
            for (int j = i + 1; j < Rows.Count; j++)
            {
                if (ReferenceEquals(Rows[j], target[i])) { existing = j; break; }
            }

            if (existing >= 0)
                Rows.Move(existing, i);
            else
                Rows.Insert(i, target[i]);
        }

        while (Rows.Count > target.Count)
            Rows.RemoveAt(Rows.Count - 1);
    }

    /// <summary>Re-evaluates every visible category header (counts and switch state).</summary>
    private void RefreshHeaders()
    {
        foreach (var header in Rows.OfType<CategoryRow>())
            header.Recompute();

        OnPropertyChanged(nameof(EnabledCount));
        OnPropertyChanged(nameof(DisabledCount));
    }

    private void OnHeaderExpandedChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ExpandAllText));
        if (!_suppressRebuild)
            RebuildRows();
    }

    private void ToggleExpandAll()
    {
        bool expand = _headers.Values.Any(h => !h.IsExpanded);

        _suppressRebuild = true;
        try
        {
            foreach (var header in _headers.Values)
                header.IsExpanded = expand;
        }
        finally
        {
            _suppressRebuild = false;
        }

        RebuildRows();
        OnPropertyChanged(nameof(ExpandAllText));
    }

    private void UpdateSummaryStatus()
    {
        string text = $"Showing {_visibleCount} of {_all.Count} connected devices";

        if (!ShowProtectedDevices)
        {
            int hidden = _all.Count(d => d.IsProtected);
            if (hidden > 0)
                text += $"  \u00B7  {hidden} protected hidden";
        }

        StatusMessage = text + ".";
    }

    private void NotifyListChanged()
    {
        OnPropertyChanged(nameof(HasNoResults));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(ExpandAllText));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(EnabledCount));
        OnPropertyChanged(nameof(DisabledCount));
        OnPropertyChanged(nameof(ProtectedCount));
    }

    private void NotifyWorkingChanged()
    {
        OnPropertyChanged(nameof(IsWorking));
        OnPropertyChanged(nameof(EmptyText));
        CommandManager.InvalidateRequerySuggested();
    }

    // ------------------------------------------------------------------
    // Enable / disable
    // ------------------------------------------------------------------

    private async Task ToggleDeviceAsync(DeviceModel? device)
    {
        if (device is null || device.IsBusy) return;

        bool enable = !device.IsEnabled;

        if (!enable)
        {
            string message = $"\u201C{device.DisplayName}\u201D will be disabled. You can enable it again at any time.";
            if (device.IsProtected)
                message += $"\n\n\u26A0 Protected device: {device.ProtectionReason}";

            bool confirmed = _dialogs.Confirm(
                device.IsProtected ? "Disable protected device?" : "Disable device?",
                message,
                device.IsProtected ? "Disable anyway" : "Disable",
                destructive: true,
                details: device.DeviceId);

            if (!confirmed) return;
        }

        await ApplyAsync(new List<DeviceModel> { device }, enable, skippedProtected: 0);
    }

    private async Task ToggleCategoryAsync(CategoryRow? header)
    {
        if (header is null) return;

        bool enable = header.WillEnable;

        var candidates = header.Devices
            .Where(d => !d.IsBusy)
            .Where(d => enable ? !d.IsEnabled : d.IsEnabled)
            .ToList();

        if (candidates.Count == 0)
        {
            _dialogs.Info("Nothing to do", $"There are no eligible devices in \u201C{header.Name}\u201D.");
            return;
        }

        // Only devices currently shown are affected, so protected devices are included
        // only when "Show protected" is on. Warn clearly when they are part of the batch.
        int protectedInBatch = enable ? 0 : candidates.Count(d => d.IsProtected);

        string verb = enable ? "Enable" : "Disable";
        string message = $"{verb} {candidates.Count} {(candidates.Count == 1 ? "device" : "devices")} in \u201C{header.Name}\u201D?";
        if (protectedInBatch > 0)
            message += $"\n\n\u26A0 {protectedInBatch} of these {(protectedInBatch == 1 ? "is a protected device" : "are protected devices")}. " +
                       "Disabling them may disconnect input, storage, display or network access.";

        string details = string.Join(Environment.NewLine, candidates.Select(d => "\u2022 " + d.DisplayName + (d.IsProtected ? "  (protected)" : "")));

        if (!_dialogs.Confirm($"{verb} all in {header.Name}?", message, verb, destructive: !enable, details: details))
            return;

        await ApplyAsync(candidates, enable, skippedProtected: 0);
    }

    /// <summary>Runs pnputil for each device in turn, then rescans and reports the outcome.</summary>
    private async Task ApplyAsync(IReadOnlyList<DeviceModel> devices, bool enable, int skippedProtected)
    {
        _operations++;
        NotifyWorkingChanged();

        int succeeded = 0, failed = 0, restartNeeded = 0;
        var errors = new StringBuilder();

        try
        {
            foreach (var device in devices)
            {
                device.IsBusy = true;
                RefreshHeaders();
                StatusMessage = $"{(enable ? "Enabling" : "Disabling")} {device.DisplayName}\u2026";

                var result = await _control.SetDeviceStateAsync(device.DeviceId, enable);
                device.IsBusy = false;

                if (result.Success)
                {
                    succeeded++;
                    if (result.RestartRequired) restartNeeded++;
                }
                else
                {
                    failed++;
                    errors.AppendLine($"{device.DisplayName}");
                    errors.AppendLine($"  {result.Message}");

                    string output = (result.StandardError + Environment.NewLine + result.StandardOutput).Trim();
                    if (output.Length > 0)
                        errors.AppendLine("  " + output.Replace(Environment.NewLine, Environment.NewLine + "  "));

                    errors.AppendLine();
                }
            }

            // Give Windows a moment to apply the change before reading the state back.
            await Task.Delay(500);
        }
        finally
        {
            foreach (var device in devices) device.IsBusy = false;
            _operations--;
            NotifyWorkingChanged();
        }

        await RefreshAsync();

        string verb = enable ? "enabled" : "disabled";
        var summary = new StringBuilder();

        if (devices.Count == 1 && failed == 0)
            summary.Append($"{devices[0].DisplayName} {verb}.");
        else
            summary.Append($"{succeeded} {verb}, {failed} failed");

        if (skippedProtected > 0) summary.Append($", {skippedProtected} protected skipped");
        if (restartNeeded > 0) summary.Append(" \u00B7 restart required to finish");

        StatusMessage = summary.ToString().TrimEnd('.') + ".";

        if (failed > 0)
        {
            _dialogs.Error(
                "Some operations failed",
                $"{failed} of {devices.Count} {(devices.Count == 1 ? "operation" : "operations")} did not complete. " +
                "The device may be in use, controlled by a parent device, or not support being switched.",
                errors.ToString().Trim());
        }
        else if (restartNeeded > 0)
        {
            _dialogs.Info("Restart required", "Windows needs to restart to finish applying the change.");
        }
    }

    // ------------------------------------------------------------------
    // Theme
    // ------------------------------------------------------------------

    private void ToggleTheme()
    {
        bool dark = !ThemeService.IsDark;
        ThemeService.Apply(dark);

        _settings.Theme = dark ? "Dark" : "Light";
        SettingsService.Save(_settings);
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsDarkMode));
        OnPropertyChanged(nameof(ThemeGlyph));
        OnPropertyChanged(nameof(ThemeToolTip));
    }

    private void OnCommandError(Exception ex) =>
        _dialogs.Error("Something went wrong", ex.Message, ex.ToString());

    public void Dispose()
    {
        ThemeService.ThemeChanged -= OnThemeChanged;
        _refreshTimer.Stop();
        _monitor.Dispose();
    }
}
