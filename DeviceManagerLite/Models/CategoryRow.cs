using DeviceManagerLite.Infrastructure;

namespace DeviceManagerLite.Models;

/// <summary>
/// The header row of a device category: name, summary and the "toggle all" switch.
/// It sits in the same flat list as the device rows, which keeps scrolling virtualised and smooth.
/// </summary>
public sealed class CategoryRow : ObservableObject
{
    private bool _isExpanded = true;
    private bool? _switchState = true;
    private bool _canToggle;
    private string _summary = "";

    public CategoryRow(string name) => Name = name;

    public string Name { get; }

    /// <summary>The devices currently shown under this header (after search/filters).</summary>
    public IReadOnlyList<DeviceModel> Devices { get; private set; } = Array.Empty<DeviceModel>();

    public event EventHandler? ExpandedChanged;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (Set(ref _isExpanded, value))
                ExpandedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>true = every device enabled, false = every device disabled, null = mixed.</summary>
    public bool? SwitchState
    {
        get => _switchState;
        private set
        {
            if (Set(ref _switchState, value))
            {
                OnPropertyChanged(nameof(WillEnable));
                OnPropertyChanged(nameof(ToggleLabel));
            }
        }
    }

    /// <summary>What clicking the switch will do: enable everything unless everything is already enabled.</summary>
    public bool WillEnable => SwitchState != true;

    public string ToggleLabel => WillEnable ? "Enable all" : "Disable all";

    public bool CanToggle
    {
        get => _canToggle;
        private set => Set(ref _canToggle, value);
    }

    public string Summary
    {
        get => _summary;
        private set => Set(ref _summary, value);
    }

    public void Update(IReadOnlyList<DeviceModel> devices)
    {
        Devices = devices;
        Recompute();
    }

    public void Recompute()
    {
        int total = Devices.Count;
        int enabled = Devices.Count(d => d.IsEnabled);

        SwitchState = enabled == total ? true : enabled == 0 ? false : null;
        Summary = $"{total} {(total == 1 ? "device" : "devices")} \u00B7 {enabled} enabled";

        CanToggle = WillEnable
            ? Devices.Any(d => !d.IsEnabled && !d.IsBusy)
            : Devices.Any(d => d.IsEnabled && !d.IsBusy);
    }
}
