namespace WindowTracking;

/// <summary>
/// Owns a WinEvent message thread and publishes effective window snapshot changes.
/// HWNDs are paired with process IDs during reconciliation because Windows can reuse them.
/// </summary>
public sealed class WindowTracker : IDisposable
{
    private readonly WindowEnumerator enumerator;
    private readonly IWindowEventSource eventSource;
    private readonly AutoResetEvent signalReady = new(false);
    private readonly ManualResetEvent stop = new(false);
    private readonly object lifecycle = new();
    private readonly Dictionary<WindowKey, TrackedWindow> current = [];
    private Thread? hookThread;
    private Thread? consumerThread;
    private int workers;
    private bool disposed;
    private long revision;
    private long lastLifetime;

    private readonly record struct WindowKey(nint Id, int ProcessId);

    public WindowTracker() : this(new WindowEnumerator(), new WinEventSource()) { }

    internal WindowTracker(WindowEnumerator enumerator, IWindowEventSource eventSource)
    {
        this.enumerator = enumerator ?? throw new ArgumentNullException(nameof(enumerator));
        this.eventSource = eventSource ?? throw new ArgumentNullException(nameof(eventSource));
    }

    public event EventHandler<WindowChange>? Changed;
    public event EventHandler<Exception>? TrackingError;
    public event EventHandler? Started;

    public IReadOnlyList<TrackedWindow> Snapshot
    {
        get { lock (lifecycle) return current.Values.ToArray(); }
    }

    public bool IsRunning { get { lock (lifecycle) return hookThread is { IsAlive: true } && consumerThread is { IsAlive: true }; } }

    public WindowSnapshot? SnapshotAfter(long previousRevision)
    {
        lock (lifecycle)
            return !disposed && revision > previousRevision ? new(revision, current.Values.ToArray()) : null;
    }

    public void Start()
    {
        lock (lifecycle)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (hookThread is { IsAlive: true } || consumerThread is { IsAlive: true }) return;
            stop.Reset();
            workers = 2;
            consumerThread = new Thread(Consume) { IsBackground = true, Name = "Taskbar Studio window state" };
            hookThread = new Thread(RunHooks) { IsBackground = true, Name = "Taskbar Studio window events" };
            consumerThread.Start();
            hookThread.Start();
        }
    }

    /// <summary>Schedules a snapshot. Signals received during a read request one more pass.</summary>
    public void Reconcile()
    {
        lock (lifecycle)
            if (!disposed) signalReady.Set();
    }

    private void RunHooks()
    {
        try
        {
            eventSource.Run(OnSignal, stop);
        }
        catch (Exception ex)
        {
            TrackingError?.Invoke(this, ex);
        }
        finally
        {
            stop.Set();
            WorkerFinished();
        }
    }

    private void Consume()
    {
        WaitHandle[] wake = [stop, signalReady];
        try
        {
            while (WaitHandle.WaitAny(wake) == 1)
            {
                try { Process(); }
                catch (Exception ex) { TrackingError?.Invoke(this, ex); }
            }
        }
        finally { WorkerFinished(); }
    }

    private void OnSignal(WindowSignal signal)
    {
        if (signal.Kind == WindowSignalKind.Reconcile && Snapshot.Count == 0)
            Started?.Invoke(this, EventArgs.Empty);
        Reconcile();
    }

    private void Process()
    {
        var snapshot = enumerator.Enumerate(stop);
        var next = new Dictionary<WindowKey, TrackedWindow>(snapshot.Count);
        WindowChange change;
        lock (lifecycle)
        {
            if (disposed) return;
            foreach (var window in snapshot)
            {
                var key = new WindowKey(window.Id, window.ProcessId);
                long lifetime = current.TryGetValue(key, out var previous) && previous.ThreadId == window.ThreadId
                    ? previous.Lifetime : ++lastLifetime;
                next.Add(key, window with { Lifetime = lifetime });
            }
            var added = next.Where(pair => !current.ContainsKey(pair.Key)).Select(pair => pair.Value).ToArray();
            var removed = current.Where(pair => !next.ContainsKey(pair.Key)).Select(pair => pair.Value).ToArray();
            var updated = next.Where(pair => current.TryGetValue(pair.Key, out var old) && old != pair.Value)
                .Select(pair => new WindowUpdate(current[pair.Key], pair.Value)).ToArray();
            change = new WindowChange(added, removed, updated);
            if (added.Length + removed.Length + updated.Length == 0) return;
            revision++;
            current.Clear();
            foreach (var pair in next) current.Add(pair.Key, pair.Value);
        }
        Changed?.Invoke(this, change);
    }

    public void Dispose()
    {
        Thread? hookWorker;
        Thread? consumerWorker;
        lock (lifecycle)
        {
            if (disposed) return;
            disposed = true;
            stop.Set();
            eventSource.Dispose();
            current.Clear();
            if (workers == 0) ReleaseWaitHandles();
            hookWorker = hookThread;
            consumerWorker = consumerThread;
        }
        if (hookWorker == Thread.CurrentThread || consumerWorker == Thread.CurrentThread) return;
        hookWorker?.Join(TimeSpan.FromSeconds(3));
        consumerWorker?.Join(TimeSpan.FromSeconds(3));
    }

    private void WorkerFinished()
    {
        lock (lifecycle)
            if (--workers == 0 && disposed) ReleaseWaitHandles();
    }

    private void ReleaseWaitHandles()
    {
        signalReady.Dispose();
        stop.Dispose();
    }
}
