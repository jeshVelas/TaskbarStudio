using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FloatingDock;

internal enum SettingsOpenResult { Submitted, NotAllowed, Busy, Unavailable, Denied, Failed }

internal sealed class WindowsSettings(Action<string>? launch = null, TaskScheduler? scheduler = null)
{
    internal const string General = "ms-settings:";
    internal const string Sound = "ms-settings:sound";
    internal const string Location = "ms-settings:privacy-location";
    internal const string Network = "ms-settings:network-status";
    internal const string Bluetooth = "ms-settings:bluetooth";
    private int opening;

    internal async Task<SettingsOpenResult> OpenAsync(string target, CancellationToken token)
    {
        if (target is not (General or Sound or Network or Bluetooth or Location)) return SettingsOpenResult.NotAllowed;
        token.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref opening, 1, 0) != 0) return SettingsOpenResult.Busy;
        try
        {
            await Task.Factory.StartNew(() =>
            {
                token.ThrowIfCancellationRequested();
                if (launch != null) launch(target);
                else
                {
                    using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, ErrorDialog = false });
                }
            }, token, TaskCreationOptions.DenyChildAttach, scheduler ?? TaskScheduler.Default).ConfigureAwait(false);
            return SettingsOpenResult.Submitted;
        }
        catch (Win32Exception ex)
        {
            return ex.NativeErrorCode switch
            {
                2 or 1155 => SettingsOpenResult.Unavailable,
                5 or 1260 => SettingsOpenResult.Denied,
                _ => SettingsOpenResult.Failed
            };
        }
        catch (UnauthorizedAccessException) { return SettingsOpenResult.Denied; }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ExternalException or PlatformNotSupportedException)
        { return SettingsOpenResult.Failed; }
        finally { Interlocked.Exchange(ref opening, 0); }
    }
}
