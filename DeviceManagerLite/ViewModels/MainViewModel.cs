using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using DeviceManagerLite.Infrastructure;
using DeviceManagerLite.Models;
using DeviceManagerLite.Services;

namespace DeviceManagerLite.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly DeviceDiscoveryService _discovery = new();
    private readonly DeviceControlService _control = new();
    private readonly DeviceMonitorService _monitor = new();
    private readonly DispatcherTimer _refreshTimer;
    private bool _isRefreshing;
    private string _searchText = "";
    private string _selectedCategory = "All";
    private string _statusMessage = "Starting device discovery...";
    private DeviceModel? _selectedDevice;
    private bool _showProtectedDevices;
    private bool _isDarkMode;

    public ObservableCollection<DeviceModel> Devices { get; } = new();
    public ICollectionView FilteredDevices { get; }
    public ObservableCollection<string> Categories { get; } =
        new(new[] { "All", "USB", "Display", "Monitor", "Network", "Bluetooth",
                    "Audio", "Input", "Camera", "Printer", "Storage", "System",
                    "Ports", "Battery", "Computer", "Other" });

    public RelayCommand RefreshCommand { get; }
    public RelayCommand EnableSelectedCommand { get; }
    public RelayCommand DisableSelectedCommand { get; }
    public RelayCommand EnableCategoryCommand { get; }
    public RelayCommand DisableCategoryCommand { get; }
    public RelayCommand ToggleProtectedCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }

    public MainViewModel()
    {
        FilteredDevices = CollectionViewSource.GetDefaultView(Devices);
        FilteredDevices.Filter = FilterDevice;

        RefreshCommand = new RelayCommand(async _ => await RefreshAsync(), _ => !IsRefreshing);
        EnableSelectedCommand = new RelayCommand(async p => await SetDeviceAsync(p as DeviceModel, true),
            p => p is DeviceModel d && !d.IsBusy && !d.IsEnabled);
        DisableSelectedCommand = new RelayCommand(async p => await SetDeviceAsync(p as DeviceModel, false),
            p => p is DeviceModel d && !d.IsBusy && d.IsEnabled && !d.IsProtected);
        EnableCategoryCommand = new RelayCommand(async _ => await SetCategoryAsync(true),
            _ => !IsRefreshing);
        DisableCategoryCommand = new RelayCommand(async _ => await SetCategoryAsync(false),
            _ => !IsRefreshing);
        ToggleProtectedCommand = new RelayCommand(_ =>
        {
            ShowProtectedDevices = !ShowProtectedDevices;
        });
        ToggleThemeCommand = new RelayCommand(_ =>
        {
            IsDarkMode = !IsDarkMode;
            ApplyTheme();
        });

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _refreshTimer.Tick += async (_, _) =>
        {
            _refreshTimer.Stop();
            await RefreshAsync();
        };

        _monitor.DevicesChanged += (_, _) =>
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                _refreshTimer.Stop();
                _refreshTimer.Start();
            });
        };

        try
        {
            _monitor.Start();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Device monitoring unavailable: {ex.Message}";
        }

        _ = RefreshAsync();
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set
        {
            if (Set(ref _isRefreshing, value))
            {
                RefreshCommand.RaiseCanExecuteChanged();
                EnableCategoryCommand.RaiseCanExecuteChanged();
                DisableCategoryCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool ShowProtectedDevices
    {
        get => _showProtectedDevices;
        set
        {
            if (Set(ref _showProtectedDevices, value))
            {
                FilteredDevices.Refresh();
                OnPropertyChanged(nameof(ProtectedButtonText));
            }
        }
    }

    public string ProtectedButtonText =>
        ShowProtectedDevices ? "Hide protected" : $"Show protected ({ProtectedCount})";

    public bool IsDarkMode
    {
        get => _isDarkMode;
        private set
        {
            if (Set(ref _isDarkMode, value))
                OnPropertyChanged(nameof(ThemeButtonText));
        }
    }

    public string ThemeButtonText => IsDarkMode ? "Light mode" : "Dark mode";

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) FilteredDevices.Refresh(); }
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set { if (Set(ref _selectedCategory, value)) FilteredDevices.Refresh(); }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public DeviceModel? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (Set(ref _selectedDevice, value))
            {
                EnableSelectedCommand.RaiseCanExecuteChanged();
                DisableSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public int DeviceCount => Devices.Count;
    public int PresentCount => Devices.Count(d => d.IsPresent);
    public int ProtectedCount => Devices.Count(d => d.IsProtected);

    private bool FilterDevice(object item)
    {
        if (item is not DeviceModel device || !device.IsPresent) return false;

        bool categoryMatch = SelectedCategory == "All" ||
            string.Equals(device.Category, SelectedCategory, StringComparison.OrdinalIgnoreCase);

        string search = SearchText.Trim();
        bool searchMatch = search.Length == 0 ||
            device.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            device.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            device.Manufacturer.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            device.DeviceId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            device.DeviceClass.Contains(search, StringComparison.OrdinalIgnoreCase);

        return categoryMatch && searchMatch &&
               (ShowProtectedDevices || !device.IsProtected);
    }

    public async Task RefreshAsync()
    {
        if (IsRefreshing) return;

        IsRefreshing = true;
        StatusMessage = "Scanning Plug and Play devices...";

        try
        {
            var discovered = await _discovery.GetDevicesAsync();

            // Keep collection mutations on the WPF UI thread.
            var existing = Devices.ToDictionary(d => d.DeviceId,
                StringComparer.OrdinalIgnoreCase);

            Devices.Clear();
            foreach (var fresh in discovered)
            {
                // Reuse objects where possible so selection and bindings remain stable.
                if (existing.TryGetValue(fresh.DeviceId, out var old))
                {
                    old.IsEnabled = fresh.IsEnabled;
                    old.IsPresent = fresh.IsPresent;
                    old.DisplayName = fresh.DisplayName;
                    old.ConfigManagerErrorCode = fresh.ConfigManagerErrorCode;
                    Devices.Add(old);
                }
                else
                {
                    Devices.Add(fresh);
                }
            }

            FilteredDevices.Refresh();
            OnPropertyChanged(nameof(DeviceCount));
            OnPropertyChanged(nameof(PresentCount));
            OnPropertyChanged(nameof(ProtectedCount));
            OnPropertyChanged(nameof(ProtectedButtonText));
            StatusMessage = $"Showing {FilteredDevices.Cast<DeviceModel>().Count()} of {Devices.Count} connected devices.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Device scan failed: {ex.Message}";
        }
        finally
        {
            IsRefreshing = false;
            EnableSelectedCommand.RaiseCanExecuteChanged();
            DisableSelectedCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task SetDeviceAsync(DeviceModel? device, bool enable)
    {
        if (device is null || device.IsBusy) return;

        if (!enable && device.IsProtected)
        {
            MessageBox.Show(device.ProtectionReason, "Protected device",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string action = enable ? "enable" : "disable";
        var answer = MessageBox.Show(
            $"Are you sure you want to {action} this device?\n\n{device.Name}\n{device.DeviceId}",
            $"{(enable ? "Enable" : "Disable")} device",
            MessageBoxButton.YesNo,
            enable ? MessageBoxImage.Question : MessageBoxImage.Warning);

        if (answer != MessageBoxResult.Yes) return;

        device.IsBusy = true;
        try
        {
            StatusMessage = $"{(enable ? "Enabling" : "Disabling")} {device.Name}...";
            var result = await _control.SetDeviceStateAsync(device.DeviceId, enable);

            if (!result.Success)
            {
                MessageBox.Show(
                    $"{result.Message}\n\n{result.StandardError}\n{result.StandardOutput}",
                    "Device operation failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                StatusMessage = result.Message;
            }

            await Task.Delay(500);
            await RefreshAsync();
        }
        finally
        {
            device.IsBusy = false;
            EnableSelectedCommand.RaiseCanExecuteChanged();
            DisableSelectedCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task SetCategoryAsync(bool enable)
    {
        if (SelectedCategory == "All")
        {
            MessageBox.Show("Choose a specific category before running a category-wide operation.",
                "Select a category", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var candidates = Devices
            .Where(d => d.Category == SelectedCategory && d.IsPresent && !d.IsBusy)
            .Where(d => enable ? !d.IsEnabled : d.IsEnabled)
            .Where(d => enable || !d.IsProtected)
            .ToList();

        if (candidates.Count == 0)
        {
            MessageBox.Show("There are no eligible devices in this category.",
                "Nothing to do", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        int skipped = Devices.Count(d => d.Category == SelectedCategory &&
                                         d.IsPresent && !enable && d.IsEnabled && d.IsProtected);

        string operation = enable ? "enable" : "disable";
        var answer = MessageBox.Show(
            $"This will {operation} {candidates.Count} device(s) in '{SelectedCategory}'.\n" +
            (skipped > 0 ? $"{skipped} protected device(s) will be skipped.\n" : "") +
            "\nContinue?",
            $"Category {operation}",
            MessageBoxButton.YesNo,
            enable ? MessageBoxImage.Question : MessageBoxImage.Warning);

        if (answer != MessageBoxResult.Yes) return;

        IsRefreshing = true;
        int succeeded = 0;
        int failed = 0;

        try
        {
            foreach (var device in candidates)
            {
                device.IsBusy = true;
                var result = await _control.SetDeviceStateAsync(device.DeviceId, enable);
                if (result.Success) succeeded++; else failed++;
                device.IsBusy = false;
            }

            // Release the category-operation guard before asking the normal
            // refresh pipeline to run; RefreshAsync intentionally ignores
            // overlapping refresh requests while IsRefreshing is true.
            IsRefreshing = false;
            await RefreshAsync();
            StatusMessage = $"Category operation completed: {succeeded} succeeded, {failed} failed, {skipped} protected skipped.";
            MessageBox.Show(StatusMessage, "Category operation",
                MessageBoxButton.OK, failed == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        finally
        {
            foreach (var device in candidates) device.IsBusy = false;
            IsRefreshing = false;
            EnableCategoryCommand.RaiseCanExecuteChanged();
            DisableCategoryCommand.RaiseCanExecuteChanged();
        }
    }

    private void ApplyTheme()
    {
        var resources = Application.Current.Resources;
        string[] keys =
        {
            "AppBackgroundBrush", "SurfaceBrush", "TextBrush", "MutedBrush",
            "BorderBrush", "HeaderBrush", "AccentBrush", "AccentForegroundBrush",
            "SuccessBackgroundBrush", "SuccessForegroundBrush", "DangerBackgroundBrush",
            "DangerForegroundBrush", "StatusBackgroundBrush", "StatusForegroundBrush",
            "AlternateRowBrush"
        };

        string[] light =
        {
            "#F4F6FA", "#FFFFFF", "#172033", "#64748B", "#E2E8F0",
            "#EEF2F7", "#2563EB", "#FFFFFF", "#DCFCE7", "#166534",
            "#FEE2E2", "#991B1B", "#E8EDF5", "#334155", "#F8FAFC"
        };
        string[] dark =
        {
            "#111827", "#1F2937", "#F3F4F6", "#A7B0C0", "#374151",
            "#273449", "#3B82F6", "#FFFFFF", "#123B2A", "#86EFAC",
            "#451F26", "#FCA5A5", "#273449", "#D1D5DB", "#243244"
        };

        var palette = IsDarkMode ? dark : light;
        for (int i = 0; i < keys.Length; i++)
            resources[keys[i]] = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(palette[i]));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _refreshTimer.Stop();
        _monitor.Dispose();
    }
}
