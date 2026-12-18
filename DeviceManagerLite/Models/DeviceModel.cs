using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DeviceManagerLite.Models;

public sealed class DeviceModel : INotifyPropertyChanged
{
    private bool _isEnabled;
    private bool _isPresent;
    private uint _configManagerErrorCode;
    private bool _isBusy;
    private string _displayName = "Unknown device";

    public string Name { get; init; } = "Unknown device";
    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (_displayName != value)
            {
                _displayName = value;
                OnPropertyChanged();
            }
        }
    }
    public string DeviceId { get; init; } = "";
    public string DeviceClass { get; init; } = "Unknown";
    public string Manufacturer { get; init; } = "Unknown";
    public string Category { get; init; } = "Other";
    public bool IsProtected { get; init; }
    public string ProtectionReason { get; init; } = "";

    public bool IsEnabled
    {
        get => _isEnabled;
        set { if (_isEnabled != value) { _isEnabled = value; OnPropertyChanged(); OnPropertyChanged(nameof(Status)); } }
    }

    public bool IsPresent
    {
        get => _isPresent;
        set { if (_isPresent != value) { _isPresent = value; OnPropertyChanged(); OnPropertyChanged(nameof(Presence)); } }
    }

    public uint ConfigManagerErrorCode
    {
        get => _configManagerErrorCode;
        set { if (_configManagerErrorCode != value) { _configManagerErrorCode = value; OnPropertyChanged(); } }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set { if (_isBusy != value) { _isBusy = value; OnPropertyChanged(); } }
    }

    public string Status => IsEnabled ? "Enabled" : "Disabled";
    public string Presence => IsPresent ? "Present" : "Not present";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
