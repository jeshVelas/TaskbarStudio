using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FloatingDock;

internal enum SearchResult { Submitted, EmptyQuery, Unsupported, ServiceUnavailable, FolderUnavailable, NoHandler, Denied, Failed }

internal interface ISearchPlatform
{
    bool SupportsSearch { get; }
    bool IndexerRunning();
    string DocumentsFolder();
    void Open(string uri);
}

// All Shell and service calls run on demand, away from the window thread.
internal sealed class DocumentSearch(ISearchPlatform platform)
{
    internal Task<SearchResult> SubmitAsync(string input, CancellationToken token) => Task.Run(() =>
    {
        string query = input.Trim();
        if (query.Length == 0) return SearchResult.EmptyQuery;
        try
        {
            if (!platform.SupportsSearch) return SearchResult.Unsupported;
            if (!platform.IndexerRunning()) return SearchResult.ServiceUnavailable;
            string folder = platform.DocumentsFolder();
            if (!Path.IsPathFullyQualified(folder)) return SearchResult.FolderUnavailable;
            string uri = "search-ms:query=" + Uri.EscapeDataString(query) +
                "&crumb=location:" + Uri.EscapeDataString(folder);
            token.ThrowIfCancellationRequested();
            platform.Open(uri);
            return SearchResult.Submitted;
        }
        catch (Win32Exception e)
        {
            return e.NativeErrorCode switch
            {
                1060 or 1058 or 1062 => SearchResult.ServiceUnavailable,
                2 or 1155 => SearchResult.NoHandler,
                5 or 1260 => SearchResult.Denied,
                _ => SearchResult.Failed
            };
        }
        catch (UnauthorizedAccessException) { return SearchResult.Denied; }
        catch (Exception e) when (e is IOException or InvalidOperationException or ExternalException or
            PlatformNotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        { return SearchResult.Failed; }
    }, token);
}

internal sealed class WindowsSearchPlatform : ISearchPlatform
{
    public bool SupportsSearch => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
    public string DocumentsFolder() => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public void Open(string uri)
    {
        using var process = Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true, ErrorDialog = false });
    }

    public bool IndexerRunning()
    {
        using var manager = OpenSCManagerW(null, null, 0x0001); // SC_MANAGER_CONNECT
        if (manager.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        using var service = OpenServiceW(manager, "WSearch", 0x0004); // SERVICE_QUERY_STATUS
        if (service.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        if (!QueryServiceStatus(service, out var status)) throw new Win32Exception(Marshal.GetLastWin32Error());
        return status.CurrentState == 4; // SERVICE_RUNNING
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint Type, CurrentState, AcceptedControls, ExitCode, ServiceExitCode, Checkpoint, WaitHint;
    }

    private sealed class ServiceHandle() : SafeHandleZeroOrMinusOneIsInvalid(true)
    {
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }

    [DllImport("advapi32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ServiceHandle OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ServiceHandle OpenServiceW(ServiceHandle manager, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(ServiceHandle service, out ServiceStatus status);
    [DllImport("advapi32.dll")]
    private static extern bool CloseServiceHandle(nint handle);
}
