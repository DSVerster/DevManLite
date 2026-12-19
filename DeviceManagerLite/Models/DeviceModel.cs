using DeviceManagerLite.Infrastructure;

namespace DeviceManagerLite.Models;

public sealed class DeviceModel : ObservableObject
{
    private bool _isEnabled;
    private bool _isPresent;
    private uint _configManagerErrorCode;
    private bool _isBusy;
    private string _displayName = "Unknown device";

    public string Name { get; init; } = "Unknown device";
    public string DeviceId { get; init; } = "";
    public string DeviceClass { get; init; } = "Unknown";
    public string Manufacturer { get; init; } = "Unknown";
    public string Category { get; init; } = "Other";
    public bool IsProtected { get; init; }
    public string ProtectionReason { get; init; } = "";

    public string DisplayName
    {
        get => _displayName;
        set => Set(ref _displayName, value);
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (!Set(ref _isEnabled, value)) return;
            NotifyStateChanged();
        }
    }

    public bool IsPresent
    {
        get => _isPresent;
        set => Set(ref _isPresent, value);
    }

    public uint ConfigManagerErrorCode
    {
        get => _configManagerErrorCode;
        set => Set(ref _configManagerErrorCode, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (!Set(ref _isBusy, value)) return;
            NotifyStateChanged();
        }
    }

    /// <summary>"Enabled", "Disabled" or "Busy" - used by the UI to pick chip colours.</summary>
    public string StatusKind => IsBusy ? "Busy" : IsEnabled ? "Enabled" : "Disabled";

    /// <summary>Text shown in the status chip.</summary>
    public string StatusText => IsBusy ? "Working\u2026" : IsEnabled ? "Enabled" : "Disabled";

    /// <summary>State of the on/off switch (true = enabled).</summary>
    public bool? SwitchState => IsEnabled;

    /// <summary>
    /// The switch is locked only while an operation runs. Protected devices can be switched too;
    /// "protected" is just a permanent marking that triggers a stronger warning before disabling.
    /// </summary>
    public bool CanToggle => !IsBusy;

    public string SwitchToolTip =>
        IsBusy ? "Working\u2026" :
        IsEnabled && IsProtected ? "Disable this protected device (asks for confirmation)" :
        IsEnabled ? "Disable this device" : "Enable this device";

    /// <summary>Second line of the row: instance ID, plus the protection reason if any.</summary>
    public string DetailText =>
        IsProtected && !string.IsNullOrWhiteSpace(ProtectionReason)
            ? $"{DeviceId}   \u00B7   {ProtectionReason}"
            : DeviceId;

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(StatusKind));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(SwitchState));
        OnPropertyChanged(nameof(CanToggle));
        OnPropertyChanged(nameof(SwitchToolTip));
    }
}
