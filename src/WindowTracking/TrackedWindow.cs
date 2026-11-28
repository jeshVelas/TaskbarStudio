namespace WindowTracking;

/// <summary>A point-in-time description of an eligible top-level desktop window.</summary>
public sealed record TrackedWindow(
    nint Id,
    string Title,
    int ProcessId,
    string? ProcessName,
    bool IsMinimized,
    bool IsActive,
    uint ThreadId = 0,
    ApplicationIdentity? Application = null)
{
    public long Lifetime { get; init; }
    public WindowInstance Instance => new(Id, ProcessId, ThreadId, Lifetime);
}

public readonly record struct WindowInstance(nint Handle, int ProcessId, uint ThreadId, long Lifetime);

public sealed record WindowSnapshot(long Revision, IReadOnlyList<TrackedWindow> Windows);
