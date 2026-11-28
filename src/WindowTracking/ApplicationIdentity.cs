namespace WindowTracking;

public enum ApplicationIdentityKind { Executable, AppUserModelId }

/// <summary>Only identifiers obtained from application metadata belong in this key.</summary>
public sealed record ApplicationIdentity
{
    public ApplicationIdentityKind Kind { get; }
    public string Value { get; }

    private ApplicationIdentity(ApplicationIdentityKind kind, string value) => (Kind, Value) = (kind, value);

    public static ApplicationIdentity? FromAppId(string? id) =>
        id is { Length: > 0 and <= 128 } && id == id.Trim() && !id.Any(char.IsControl)
            ? new(ApplicationIdentityKind.AppUserModelId, id) : null;

    public static ApplicationIdentity? FromExecutable(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal))
            return null;
        try
        {
            string full = Path.GetFullPath(path);
            if (!Path.GetExtension(full).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            // Keep directory and file casing: Windows supports case-sensitive directories.
            if (full[1] == ':') full = char.ToUpperInvariant(full[0]) + full[1..];
            return new(ApplicationIdentityKind.Executable, full);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException) { return null; }
    }
}

internal static class WindowApplicationIdentity
{
    internal static bool IsFrame(string? path, string windowClass) =>
        windowClass == "ApplicationFrameWindow" ||
        string.Equals(Path.GetFileName(path), "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);

    private static readonly string SystemFrameHost = Path.Combine(Environment.SystemDirectory, "ApplicationFrameHost.exe");

    internal static bool IsSystemFrame(string? path, string windowClass) =>
        windowClass == "ApplicationFrameWindow" && string.Equals(path, SystemFrameHost, StringComparison.OrdinalIgnoreCase);

    // A frame may contain UI from a different process. Every relevant content child
    // must agree. A missing or conflicting child identity makes attribution uncertain.
    internal static ApplicationIdentity? Hosted(string? explicitId, IEnumerable<string?> contentAppIds)
    {
        var result = ApplicationIdentity.FromAppId(explicitId);
        if (explicitId != null && (result == null || !IsPackagedId(result.Value))) return null;
        foreach (var id in contentAppIds)
        {
            var child = ApplicationIdentity.FromAppId(id);
            if (child == null || !IsPackagedId(child.Value) || (result != null && result != child)) return null;
            result = child;
        }
        return result;
    }

    private static bool IsPackagedId(string id)
    {
        int separator = id.IndexOf('!');
        return separator > 0 && separator < id.Length - 1 && separator == id.LastIndexOf('!');
    }

    internal static ApplicationIdentity? Direct(string? explicitId, string? processAppId, string? path, string windowClass)
    {
        if (IsFrame(path, windowClass)) return null;
        if (explicitId != null) return ApplicationIdentity.FromAppId(explicitId);
        string? file = Path.GetFileName(path)?.ToUpperInvariant();
        if (file == "EXPLORER.EXE" && windowClass is not ("CabinetWClass" or "ExploreWClass")) return null;
        if (processAppId != null) return ApplicationIdentity.FromAppId(processAppId);
        // A shared runtime's executable identifies the host, not its guest.
        if (file is "DLLHOST.EXE" or "RUNDLL32.EXE" or "APPLICATIONFRAMEHOST.EXE" or "WWAHOST.EXE" or
            "MMC.EXE" or "DOTNET.EXE" or "JAVA.EXE" or "JAVAW.EXE" or "PYTHON.EXE" or "PYTHONW.EXE" or
            "NODE.EXE" or "ELECTRON.EXE" or "WSCRIPT.EXE" or "CSCRIPT.EXE" or "CONHOST.EXE" or
            "MSEDGE.EXE" or "CHROME.EXE" or "MSEDGEWEBVIEW2.EXE" or "POWERSHELL.EXE" or "PWSH.EXE" or
            "MSHTA.EXE" or "PY.EXE") return null;
        return ApplicationIdentity.FromExecutable(path);
    }
}
