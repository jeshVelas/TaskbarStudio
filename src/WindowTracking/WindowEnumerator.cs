namespace WindowTracking;

/// <summary>Reads one snapshot of eligible top-level windows. This class does not retain titles.</summary>
public sealed class WindowEnumerator
{
    private readonly IWindowPlatform platform;
    private readonly HashSet<int> excludedProcesses;
    private readonly Lazy<string?> floatingDockPath;

    public WindowEnumerator() : this(new Win32WindowPlatform(), DefaultExcludedProcesses())
        => floatingDockPath = new Lazy<string?>(FindFloatingDockPath);

    internal WindowEnumerator(IWindowPlatform platform, IEnumerable<int> excludedProcesses, string? floatingDockPath = null)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.excludedProcesses = excludedProcesses.ToHashSet();
        this.floatingDockPath = new Lazy<string?>(() => NormalizePath(floatingDockPath));
    }

    public IReadOnlyList<TrackedWindow> Enumerate() => Enumerate(null);

    internal IReadOnlyList<TrackedWindow> Enumerate(WaitHandle? stop)
    {
        nint active = platform.GetForegroundWindow();
        var result = new List<TrackedWindow>();
        string? dockPath = floatingDockPath.Value;
        foreach (var candidate in platform.EnumerateCandidates(stop))
        {
            var current = excludedProcesses.Contains(candidate.ProcessId)
                ? candidate with { IsOwnProcess = true }
                : candidate;
            if (dockPath != null && NormalizePath(current.ExecutablePath) is string path &&
                StringComparer.OrdinalIgnoreCase.Equals(path, dockPath))
                current = current with { IsOwnProcess = true };
            if (!WindowEligibility.IsEligible(current)) continue;

            result.Add(new TrackedWindow(current.Id, current.Title, current.ProcessId,
                current.ProcessName, current.IsMinimized, current.Id == active, current.ThreadId, current.Application));
        }
        // An owned modal dialog/menu can hold foreground without having its own taskbar
        // entry. Keep its eligible owner active; an eligible APPWINDOW keeps its own focus.
        if (active != 0 && !result.Any(window => window.Id == active))
        {
            var visited = new HashSet<nint>();
            for (int depth = 0; depth < 32 && active != 0 && visited.Add(active); depth++)
            {
                active = platform.GetOwner(active);
                int index = result.FindIndex(window => window.Id == active);
                if (index < 0) continue;
                result[index] = result[index] with { IsActive = true };
                break;
            }
        }
        return result;
    }

    private static IEnumerable<int> DefaultExcludedProcesses()
    {
        yield return Environment.ProcessId;
    }

    private static string? FindFloatingDockPath()
    {
        var processes = System.Diagnostics.Process.GetProcessesByName("FloatingDock");
        try
        {
            foreach (var process in processes)
            {
                try { return NormalizePath(process.MainModule?.FileName); }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            }
        }
        finally { foreach (var process in processes) process.Dispose(); }
        return null;
    }

    private static string? NormalizePath(string? path) =>
        string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);
}
