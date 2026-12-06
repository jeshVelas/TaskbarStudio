using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace WindowTracking;

/// <summary>Documented Win32 window queries, isolated from eligibility policy.</summary>
internal sealed class Win32WindowPlatform : IWindowPlatform
{
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExAppWindow = 0x00040000L;
    private const long WsExNoActivate = 0x08000000L;
    private const uint GaRoot = 2;
    private const int DwmwaCloaked = 14;
    private const uint ProcessQueryLimitedInformation = 0x1000;

    private delegate bool EnumWindowsCallback(nint hwnd, nint parameter);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool EnumChildWindows(nint parent, EnumWindowsCallback callback, nint parameter);
    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint hwnd, StringBuilder name, int capacity);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetApplicationUserModelId(nint process, ref uint length, StringBuilder appId);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern int GetWindowTextW(nint hwnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", ExactSpelling = true, SetLastError = true)]
    private static extern nint GetWindowLongPtr64(nint hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", ExactSpelling = true, SetLastError = true)]
    private static extern int GetWindowLong32(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "GetForegroundWindow", ExactSpelling = true)]
    private static extern nint GetForegroundWindowNative();

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder path, ref uint size);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);

    public nint GetForegroundWindow() => GetForegroundWindowNative();
    public nint GetOwner(nint window) => GetWindow(window, 4); // GW_OWNER, not GetParent.

    private sealed record ProcessMetadata(string? Name, string? Path, string? AppId, bool IdentityRead);

    public IEnumerable<WindowCandidate> EnumerateCandidates(WaitHandle? stop = null)
    {
        var windows = new List<WindowCandidate>();
        var processes = new Dictionary<int, ProcessMetadata>();
        ProcessMetadata Lookup(int pid)
        {
            if (!processes.TryGetValue(pid, out var metadata))
                processes.Add(pid, metadata = TryGetProcessIdentity(pid));
            return metadata;
        }
        EnumWindowsCallback callback = (hwnd, _) =>
        {
            if (stop?.WaitOne(0) == true) return false;
            try
            {
                uint threadId = GetWindowThreadProcessId(hwnd, out uint pid);
                // GetWindowTextW sends WM_GETTEXT synchronously to same-process windows.
                // The dock's UI thread may already be waiting for this worker at shutdown.
                if (threadId == 0 || pid == 0 || pid == Environment.ProcessId) return true;
                var candidate = ReadCandidate(hwnd, threadId, checked((int)pid));
                if (!WindowEligibility.IsEligible(candidate)) return true;
                var metadata = Lookup(candidate.ProcessId);
                string windowClass = candidate.WindowClass;
                ApplicationIdentity? identity = null;
                if (windowClass.Length != 0 && WindowAppIdProperty.TryRead(hwnd, out var explicitId))
                {
                    if (WindowApplicationIdentity.IsSystemFrame(metadata.Path, windowClass))
                        identity = ReadFrame(hwnd, pid, explicitId, Lookup, stop);
                    else if (explicitId != null || metadata.IdentityRead)
                        identity = WindowApplicationIdentity.Direct(explicitId, metadata.AppId, metadata.Path, windowClass);
                }
                if (GetWindowThreadProcessId(hwnd, out uint owner) == threadId && owner == pid)
                    windows.Add(candidate with { ProcessName = metadata.Name, ExecutablePath = metadata.Path, Application = identity });
            }
            catch (Win32Exception) { }
            catch (InvalidOperationException) { }
            return true;
        };

        if (!EnumWindows(callback, 0) && stop?.WaitOne(0) != true)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudieron enumerar las ventanas.");
        GC.KeepAlive(callback);
        return windows;
    }

    private static string ClassName(nint hwnd)
    {
        var name = new StringBuilder(256);
        return GetClassNameW(hwnd, name, name.Capacity) == 0 ? string.Empty : name.ToString();
    }

    private static ApplicationIdentity? ReadFrame(nint frame, uint owner, string? explicitId,
        Func<int, ProcessMetadata> lookup, WaitHandle? stop)
    {
        var content = new List<string?>();
        EnumChildWindows(frame, (child, _) =>
        {
            if (stop?.WaitOne(0) == true) return false;
            if (ClassName(child) != "Windows.UI.Core.CoreWindow") return true;
            uint thread = GetWindowThreadProcessId(child, out uint pid);
            string? id = pid != 0 && pid != owner ? lookup((int)pid).AppId : null;
            content.Add(thread != 0 && GetWindowThreadProcessId(child, out uint current) == thread &&
                current == pid && GetAncestor(child, GaRoot) == frame ? id : null);
            return true;
        }, 0);
        return stop?.WaitOne(0) == true ? null : WindowApplicationIdentity.Hosted(explicitId, content);
    }

    private static WindowCandidate ReadCandidate(nint hwnd, uint threadId, int processId)
    {
        long extendedStyle = GetExtendedStyle(hwnd).ToInt64();
        bool cloaked = DwmGetWindowAttribute(hwnd, DwmwaCloaked, out int cloakedValue, sizeof(int)) == 0 &&
            cloakedValue != 0;
        var candidate = new WindowCandidate(hwnd, GetAncestor(hwnd, GaRoot), string.Empty, processId,
            null, IsWindowVisible(hwnd), IsIconic(hwnd),
            (extendedStyle & WsExToolWindow) != 0, (extendedStyle & WsExAppWindow) != 0,
            cloaked, processId == Environment.ProcessId, ThreadId: threadId, OwnerId: GetWindow(hwnd, 4),
            IsNoActivate: (extendedStyle & WsExNoActivate) != 0, WindowClass: ClassName(hwnd));
        // Structural classification precedes title/process identity queries. Window text
        // remains display data for legitimate applications, never an eligibility rule.
        if (!WindowEligibility.IsEligible(candidate)) return candidate;
        int capacity = 256;
        var title = new StringBuilder(capacity);
        int length;
        do
        {
            length = GetWindowTextW(hwnd, title, title.Capacity);
            if (length < title.Capacity - 1 || title.Capacity >= 4096) break;
            title.EnsureCapacity(Math.Min(title.Capacity * 2, 4096));
        } while (true);

        return candidate with { Title = title.ToString() };
    }

    private static nint GetExtendedStyle(nint hwnd)
    {
        if (IntPtr.Size == 8) return GetWindowLongPtr64(hwnd, GwlExStyle);
        return new nint(GetWindowLong32(hwnd, GwlExStyle));
    }

    // QueryFullProcessImageNameW avoids constructing System.Diagnostics.Process for a
    // process that may exit between EnumWindows and metadata lookup.
    private static ProcessMetadata TryGetProcessIdentity(int processId)
    {
        nint process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == 0) return new(null, null, null, false);
        try
        {
            var path = new StringBuilder(1024);
            uint capacity = (uint)path.Capacity;
            string? fullPath = QueryFullProcessImageName(process, 0, path, ref capacity) ? path.ToString() : null;
            var appId = new StringBuilder(256);
            uint length = (uint)appId.Capacity;
            int status = GetApplicationUserModelId(process, ref length, appId);
            // APPMODEL_ERROR_NO_PACKAGE / NO_APPLICATION are conclusive absence.
            return new(Path.GetFileNameWithoutExtension(fullPath), fullPath, status == 0 ? appId.ToString() : null,
                status is 0 or 15700 or 15703);
        }
        catch (ArgumentException) { return new(null, null, null, false); }
        finally { _ = CloseHandle(process); }
    }
}
