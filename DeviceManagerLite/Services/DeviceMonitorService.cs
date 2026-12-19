using System.Management;

namespace DeviceManagerLite.Services;

public sealed class DeviceMonitorService : IDisposable
{
    private ManagementEventWatcher? _watcher;
    public event EventHandler? DevicesChanged;

    public void Start()
    {
        if (_watcher is not null)
            return;

        // EventType 2 = arrival; EventType 3 = removal.
        var query = new WqlEventQuery(
            "SELECT * FROM Win32_DeviceChangeEvent WHERE EventType = 2 OR EventType = 3");

        _watcher = new ManagementEventWatcher(query);
        _watcher.EventArrived += OnEventArrived;
        _watcher.Start();
    }

    private void OnEventArrived(object sender, EventArrivedEventArgs e)
    {
        // Raised on a WMI worker thread - subscribers must marshal to the UI thread.
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_watcher is null)
            return;

        _watcher.EventArrived -= OnEventArrived;
        try { _watcher.Stop(); } catch { /* ignore */ }
        _watcher.Dispose();
        _watcher = null;
    }
}
