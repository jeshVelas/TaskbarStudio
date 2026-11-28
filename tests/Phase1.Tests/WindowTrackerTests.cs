using System.Collections.Concurrent;
using WindowTracking;

namespace Phase1.Tests;

internal static partial class Program
{
    private static void TestWindowTracker()
    {
        Test("Window tracker dispatches live changes, coalesces duplicates, and stops cleanly", _ =>
        {
            var platform = new FakeWindowPlatform();
            var source = new FakeWindowEventSource();
            using var tracker = new WindowTracker(new WindowEnumerator(platform, []), source);
            var changes = new ConcurrentQueue<WindowChange>();
            tracker.Changed += (_, change) => changes.Enqueue(change);
            tracker.Start();
            Check(source.Started.Wait(TimeSpan.FromSeconds(2)), "Hook source did not start");
            platform.Set([Candidate(0x101, "Editor", false)], active: 0);
            source.Emit(new WindowSignal(WindowSignalKind.Create, 0x101));
            WaitUntil(() => tracker.Snapshot.Count == 1, "Live create was not consumed");
            WaitUntil(() => changes.Count == 1, "Live change was not published");
            source.Emit(new WindowSignal(WindowSignalKind.NameChange, 0x101));
            Thread.Sleep(100);
            Check(changes.Count == 1, "Duplicate signal published unchanged state");

            platform.Set([Candidate(0x101, "Editor - saved", false)], active: 0);
            source.Emit(new WindowSignal(WindowSignalKind.NameChange, 0x101));
            WaitUntil(() => changes.Count == 2, "Title update missing");
            Check(changes.Last().Updated.Single().Current.Title == "Editor - saved", "Wrong updated title");

            platform.Set([Candidate(0x101, "Editor - saved", true)], active: 0x101);
            source.Emit(new WindowSignal(WindowSignalKind.Foreground, 0x101));
            WaitUntil(() => changes.Count == 3, "Active-state update missing");
            Check(tracker.Snapshot.Single().IsActive, "Active state missing");

            platform.Set([], active: 0);
            source.Emit(new WindowSignal(WindowSignalKind.Destroy, 0x101));
            WaitUntil(() => tracker.Snapshot.Count == 0, "Destroy not processed");
            Check(changes.Last().Removed.Single().Id == (nint)0x101, "Removed window missing");

            // Even if event payloads are stale or out of order, reconciliation reflects current OS state.
            platform.Set([Candidate(0x202, "Current", true)], active: 0x202);
            source.Emit(new WindowSignal(WindowSignalKind.Show, 0x101));
            WaitUntil(() => tracker.Snapshot.SingleOrDefault()?.Id == (nint)0x202, "Reconciliation failed");
            int beforeDispose = changes.Count;
            tracker.Dispose();
            Check(source.Disposed, "Event source was not disposed");
            source.EmitAfterDispose(new WindowSignal(WindowSignalKind.Destroy, 0x202));
            Thread.Sleep(100);
            Check(changes.Count == beforeDispose && !tracker.IsRunning, "Notifications or worker remained after Dispose");
        });
        Test("FloatingDock exclusion uses executable identity, not a similar third-party title", _ =>
        {
            var dockPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "TaskbarStudio", "FloatingDock.exe"));
            var platform = new FakeWindowPlatform();
            platform.Set([
                Candidate(0x301, "Taskbar Studio · Dock", false) with { ProcessId = 3001, ProcessName = "FloatingDock", ExecutablePath = dockPath },
                Candidate(0x302, "TaskbarStudio - Antigravity IDE - FloatingDock.exe", false) with { ProcessId = 3002, ProcessName = "Antigravity IDE", ExecutablePath = @"C:\Apps\Antigravity.exe" }
            ], active: 0);
            var enumerator = new WindowEnumerator(platform, [], dockPath);
            var snapshot = enumerator.Enumerate();
            Check(snapshot.Count == 1 && snapshot[0].Id == (nint)0x302,
                "Did not exclude product executable or excluded a third party by its title");
        });
    }

    private static void WaitUntil(Func<bool> condition, string message)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && timer.Elapsed < TimeSpan.FromSeconds(2)) Thread.Sleep(10);
        Check(condition(), message);
    }

    private static void TestTrackerResources()
    {
        Test("One pending snapshot for a burst during enumeration", _ =>
        {
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            using var excess = new ManualResetEventSlim();
            int reads = 0;
            var platform = new CountingPlatform(() =>
            {
                int read = Interlocked.Increment(ref reads);
                if (read > 2) excess.Set();
                if (read != 1) return;
                entered.Set();
                if (!release.Wait(2000)) throw new TimeoutException("Enumeration gate");
            });
            using var tracker = new WindowTracker(new WindowEnumerator(platform, []), new FakeWindowEventSource());
            tracker.Start();
            Check(entered.Wait(2000), "First enumeration did not start");
            for (int i = 0; i < 24; i++) tracker.Reconcile();
            release.Set();
            WaitUntil(() => Volatile.Read(ref reads) >= 2, "Lost signal during enumeration");
            excess.Wait(200);
            tracker.Dispose();
            Check(reads == 2, $"One initial read + 24 signals produced {reads} enumerations");
        });
        Test("Close from a tracking callback and ignore late reconciliation", _ =>
        {
            using var returned = new ManualResetEventSlim();
            var source = new FakeWindowEventSource();
            var platform = new FakeWindowPlatform();
            platform.Set([Candidate(1, "Owned", false)], 0);
            using var tracker = new WindowTracker(new WindowEnumerator(platform, []), source);
            Thread? consumer = null;
            tracker.Changed += (_, _) =>
            {
                consumer = Thread.CurrentThread;
                tracker.Dispose();
                returned.Set();
            };
            tracker.Start();
            Check(returned.Wait(4000) && consumer!.Join(2000), "Consumer did not finish callback shutdown");
            tracker.Reconcile();
            Check(source.Disposed && tracker.Snapshot.Count == 0, "Closed tracker retained window state");
        });
        Test("A slow enumeration can finish safely after the close timeout", _ =>
        {
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            Thread? worker = null;
            var platform = new CountingPlatform(() =>
            {
                worker = Thread.CurrentThread;
                entered.Set();
                release.Wait();
            });
            using var tracker = new WindowTracker(new WindowEnumerator(platform, []), new FakeWindowEventSource());
            int published = 0;
            tracker.Changed += (_, _) => Interlocked.Increment(ref published);
            tracker.Start();
            try
            {
                Check(entered.Wait(2000), "Read did not start");
                tracker.Dispose();
                tracker.Reconcile();
            }
            finally { release.Set(); }
            Check(worker!.Join(2000) && published == 0 && tracker.Snapshot.Count == 0, "Late read published after shutdown");
        });
    }

    private sealed class CountingPlatform(Action onRead) : IWindowPlatform
    {
        public nint GetForegroundWindow() => 0;
        public IEnumerable<WindowCandidate> EnumerateCandidates(WaitHandle? stop = null) { onRead(); return [Candidate(2, "Test", false)]; }
    }

    private sealed class MessageProbe : Form
    {
        public int TitleQueries, IconQueries;
        public Action? OnIconQuery;
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x000D) TitleQueries++;
            if (m.Msg == 0x007F)
            {
                IconQueries++;
                OnIconQuery?.Invoke();
                m.Result = 0;
                return;
            }
            base.WndProc(ref m);
        }
    }

    private static void CheckOwnWindowQuery()
    {
        using var form = new MessageProbe();
        _ = form.Handle;
        var enumerator = new WindowEnumerator();
        int before = form.TitleQueries;
        enumerator.Enumerate();
        Check(form.TitleQueries == before, "Enumerator requested the title of its own UI window");
    }

    private static void CheckIconCancellation()
    {
        using var stop = new CancellationTokenSource();
        using var form = new MessageProbe();
        _ = form.Handle;
        int initial = form.IconQueries;
        form.OnIconQuery = stop.Cancel;
        using var icon = FloatingDock.WindowIconProvider.TryLoad(form.Handle, stop.Token);
        Check(form.IconQueries == initial + 1 && icon == null, "Lookup continued after cancellation");
    }

    private static WindowCandidate Candidate(nint id, string title, bool active) =>
        new(id, id, title, 1234, "test", true, false, false, false, false, false,
            @"C:\Apps\Test.exe");

    private sealed class FakeWindowPlatform : IWindowPlatform
    {
        private WindowCandidate[] windows = [];
        private nint active;
        public nint GetForegroundWindow() => active;
        public IEnumerable<WindowCandidate> EnumerateCandidates(WaitHandle? stop = null) => Volatile.Read(ref windows);
        internal void Set(WindowCandidate[] value, nint active)
        {
            Volatile.Write(ref windows, value);
            this.active = active;
        }
    }

    private sealed class FakeWindowEventSource : IWindowEventSource
    {
        private Action<WindowSignal>? callback;
        private readonly ManualResetEventSlim quit = new();
        public ManualResetEventSlim Started { get; } = new();
        public bool Disposed { get; private set; }

        public void Run(Action<WindowSignal> onSignal, WaitHandle stop)
        {
            callback = onSignal;
            Started.Set();
            onSignal(new WindowSignal(WindowSignalKind.Reconcile, 0));
            WaitHandle.WaitAny([quit.WaitHandle, stop]);
        }

        public void RequestReconcile() => callback?.Invoke(new WindowSignal(WindowSignalKind.Reconcile, 0));
        public void Emit(WindowSignal signal) => callback?.Invoke(signal);
        public void EmitAfterDispose(WindowSignal signal) => callback?.Invoke(signal);
        public void Dispose()
        {
            Disposed = true;
            callback = null;
            quit.Set();
        }
    }
}
