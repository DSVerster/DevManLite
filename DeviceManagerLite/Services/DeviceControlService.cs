using System.Diagnostics;

namespace DeviceManagerLite.Services;

public sealed record DeviceOperationResult(
    bool Success, string Message, int ExitCode, string StandardOutput, string StandardError);

public sealed class DeviceControlService
{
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

            bool success = process.ExitCode == 0;
            string message = success
                ? $"pnputil accepted the {(enable ? "enable" : "disable")} request."
                : $"pnputil failed with exit code {process.ExitCode}.";

            return new(success, message, process.ExitCode, stdout, stderr);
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
