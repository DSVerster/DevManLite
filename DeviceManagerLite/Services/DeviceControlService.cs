using System.Diagnostics;

namespace DeviceManagerLite.Services;

public sealed record DeviceOperationResult(
    bool Success,
    string Message,
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool RestartRequired = false);

public sealed class DeviceControlService
{
    // pnputil returns this when the operation worked but Windows needs a restart to finish it.
    private const int ErrorSuccessRebootRequired = 3010;

    public async Task<DeviceOperationResult> SetDeviceStateAsync(
        string deviceId, bool enable, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return new(false, "The device instance ID is empty.", -1, "", "");

        var startInfo = new ProcessStartInfo
        {
            FileName = "pnputil.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        startInfo.ArgumentList.Add(enable ? "/enable-device" : "/disable-device");
        startInfo.ArgumentList.Add(deviceId);

        try
        {
            using var process = new Process { StartInfo = startInfo };
            process.Start();

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            using var registration = cancellationToken.Register(() =>
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
                catch { /* Process may already have exited. */ }
            });

            await process.WaitForExitAsync(cancellationToken);
            string stdout = await stdoutTask;
            string stderr = await stderrTask;

            int code = process.ExitCode;
            bool restart = code == ErrorSuccessRebootRequired;
            bool success = code == 0 || restart;
            string verb = enable ? "enable" : "disable";

            string message = !success
                ? $"pnputil failed with exit code {code}."
                : restart
                    ? $"The {verb} request succeeded, but Windows needs a restart to finish it."
                    : $"pnputil accepted the {verb} request.";

            return new(success, message, code, stdout, stderr, restart);
        }
        catch (OperationCanceledException)
        {
            return new(false, "The operation was cancelled.", -1, "", "");
        }
        catch (Exception ex)
        {
            return new(false, $"Could not run pnputil: {ex.Message}", -1, "", ex.ToString());
        }
    }
}
