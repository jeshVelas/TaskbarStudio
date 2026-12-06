using System.Collections.Concurrent;
using System.Reflection;
using ApplicationGrouping;
using FloatingDock;
using Personalization;
using WindowActions;
using WindowTracking;
using ApplicationIdentity = WindowTracking.ApplicationIdentity;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal sealed class AuxiliaryPlatform : IWindowPlatform
{
    private WindowCandidate[] candidates = [];
    private nint active;
    private int reads;
    internal int Reads => Volatile.Read(ref reads);
    public nint GetForegroundWindow() => active;
    public nint GetOwner(nint window) => Volatile.Read(ref candidates).FirstOrDefault(c => c.Id == window)?.OwnerId ?? 0;
    public IEnumerable<WindowCandidate> EnumerateCandidates(WaitHandle? stop = null)
    { Interlocked.Increment(ref reads); return Volatile.Read(ref candidates); }
    internal void Set(nint foreground, params WindowCandidate[] windows) { active = foreground; Volatile.Write(ref candidates, windows); }
}

internal sealed class AuxiliaryEvents : IWindowEventSource
{
    private Action<WindowSignal>? callback;
    internal readonly ManualResetEventSlim Ready = new();
    public void Run(Action<WindowSignal> signal, WaitHandle stop)
    { callback = signal; Ready.Set(); signal(new(WindowSignalKind.Reconcile, 0)); stop.WaitOne(); }
    public void RequestReconcile() => callback?.Invoke(new(WindowSignalKind.Reconcile, 0));
    internal void Emit(WindowSignalKind kind, nint window) => callback?.Invoke(new(kind, window));
    public void Dispose() { callback = null; }
}

internal static partial class Program
{
    internal static WindowCandidate AppCandidate(nint id, string process = "brave", ApplicationIdentity? identity = null) =>
        new(id, id, "fixture", 1234, process, true, false, false, false, false, false,
            @"C:\Apps\fixture.exe", 17, identity ?? ApplicationIdentity.FromExecutable(@"C:\Apps\fixture.exe"), WindowClass: "FixtureMain");
    internal static WindowCandidate ShellPopup(nint id, nint owner) => AppCandidate(id, "explorer") with
    {
        OwnerId = owner, IsNoActivate = true, WindowClass = "Microsoft.UI.Content.PopupWindowSiteBridge", Application = null
    };

    private static bool PreviousEligibility(WindowCandidate c) => c.Id != 0 && c.RootId == c.Id && c.ProcessId > 0 &&
        !c.IsOwnProcess && !c.IsCloaked && c.IsVisible && !c.IsToolWindow && (c.HasAppWindowStyle || c.Title.Length > 0);

    private static void AuxiliaryClassification()
    {
        var menu = ShellPopup(101, 100); // Structure captured from the real Shell; no captured title.
        Check(PreviousEligibility(menu) && !WindowEligibility.IsEligible(menu), "Observed popup was not rejected by the repaired policy");
        foreach (string title in new[] { "", "ContextMenu", "explorer.exe", "Fixture document" })
        {
            Check(!WindowEligibility.IsEligible(menu with { Title = title }), "Menu classification depends on title");
            Check(WindowEligibility.IsEligible(AppCandidate(102) with { Title = title }), "Titleless/renamed legitimate root was lost");
        }
        Check(!WindowEligibility.IsEligible(menu with { OwnerId = 0 }) &&
            !WindowEligibility.IsEligible(menu with { IsNoActivate = false }), "Owner and noactivate must independently exclude auxiliary roots");
        Check(WindowEligibility.IsEligible(menu with { HasAppWindowStyle = true }), "Explicit APPWINDOW opt-in for a custom root was ignored");
        foreach (string cls in new[] { "#32768", "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            Check(!WindowEligibility.IsEligible(AppCandidate(103) with { WindowClass = cls, HasAppWindowStyle = true }), "System surface accepted as an application");
        foreach (string process in new[] { "explorer", "notepad", "CalculatorApp", "brave" })
            Check(WindowEligibility.IsEligible(AppCandidate(104, process) with { WindowClass = process == "explorer" ? "CabinetWClass" : "FixtureMain" }),
                "A legitimate application was globally excluded by process name");
        Check(WindowEligibility.IsEligible(AppCandidate(105) with { WindowClass = "#32770", Title = "" }) &&
            WindowEligibility.IsEligible(AppCandidate(106) with { IsMinimized = true }), "Independent dialog or minimized main window was lost");
        foreach (var invalid in new[] { AppCandidate(107) with { IsVisible = false }, AppCandidate(108) with { IsCloaked = true },
            AppCandidate(109) with { IsToolWindow = true, HasAppWindowStyle = true }, AppCandidate(110) with { RootId = 100 },
            AppCandidate(111) with { IsOwnProcess = true } })
            Check(!WindowEligibility.IsEligible(invalid), "Existing eligibility guard regressed");
    }

    private static void AuxiliaryReconciliation()
    {
        var platform = new AuxiliaryPlatform();
        var events = new AuxiliaryEvents();
        var main = AppCandidate(201);
        var popup = ShellPopup(202, main.Id);
        platform.Set(main.Id, main, popup, popup with { Id = 203, RootId = 203, WindowClass = "#32768" });
        using var tracker = new WindowTracker(new WindowEnumerator(platform, []), events);
        var changes = new ConcurrentQueue<WindowChange>();
        tracker.Changed += (_, change) => changes.Enqueue(change);
        tracker.Start();
        Check(events.Ready.Wait(2000), "Event fixture did not start");
        WaitUntil(() => tracker.Snapshot.Count == 1, "Initial snapshot retained menu windows");
        Check(tracker.Snapshot.Single().Id == main.Id, "Initial snapshot lost the real application");
        foreach (var kind in new[] { WindowSignalKind.Create, WindowSignalKind.Show, WindowSignalKind.Foreground,
            WindowSignalKind.NameChange, WindowSignalKind.Hide, WindowSignalKind.Destroy, WindowSignalKind.Reconcile })
        {
            int reads = platform.Reads;
            platform.Set(popup.Id, main, popup);
            events.Emit(kind, popup.Id);
            WaitUntil(() => platform.Reads > reads, "Event did not reconcile");
            WaitUntil(() => tracker.Snapshot.Count == 1 && tracker.Snapshot.Single().IsActive, "Popup focus did not stay with its eligible owner");
            Check(tracker.Snapshot.All(w => w.Id != popup.Id) && changes.All(c => c.Added.All(w => w.Id != popup.Id)),
                "A transient popup reached internal tracker state");
        }
        var optIn = popup with { HasAppWindowStyle = true, Application = main.Application };
        platform.Set(optIn.Id, main, optIn); events.Emit(WindowSignalKind.Show, optIn.Id);
        WaitUntil(() => tracker.Snapshot.Count == 2 && tracker.Snapshot.Any(w => w.Id == optIn.Id && w.IsActive), "APPWINDOW root lost independent focus");
        platform.Set(popup.Id, main, popup); events.Emit(WindowSignalKind.Show, popup.Id);
        WaitUntil(() => tracker.Snapshot.Count == 1, "A window becoming auxiliary was retained internally");
        using var groups = new ApplicationGroups([]);
        groups.Reconcile(tracker.SnapshotAfter(-1)!);
        Check(groups.Groups.Count == 1 && groups.Groups.Single().Count == 1, "Filtered popup created/inflated a group");
        platform.Set(210, main, ShellPopup(210, 211), ShellPopup(211, 210)); events.RequestReconcile();
        int cycleRead = platform.Reads; events.RequestReconcile();
        WaitUntil(() => platform.Reads > cycleRead, "Cyclic owner chain hung reconciliation");
        Check(tracker.Snapshot.Count == 1, "Owner cycle invented an application");
    }

    private sealed class NoActivateFixture : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle = (p.ExStyle & ~0x40000) | 0x08000000; return p; }
        }
    }

    private static void AuxiliaryNativeMetadata()
    {
        using var owner = new Form { ShowInTaskbar = false };
        using var auxiliary = new NoActivateFixture { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false };
        auxiliary.Owner = owner;
        _ = auxiliary.Handle;
        uint thread = DockSmoke.GetWindowThreadProcessIdForTest(auxiliary.Handle, out int pid);
        var read = typeof(Win32WindowPlatform).GetMethod("ReadCandidate", BindingFlags.Static | BindingFlags.NonPublic)!;
        var candidate = (WindowCandidate)read.Invoke(null, [auxiliary.Handle, thread, pid])!;
        var action = new Win32WindowActionPlatform().Inspect(auxiliary.Handle)!;
        Check(candidate.OwnerId == owner.Handle && candidate.IsNoActivate && candidate.WindowClass.Length > 0 &&
            action.OwnerId == candidate.OwnerId && action.IsNoActivate == candidate.IsNoActivate && action.WindowClass == candidate.WindowClass,
            "Enumeration/action adapters disagree about native auxiliary structure");
        Check(!WindowEligibility.IsEligible(candidate with { IsOwnProcess = false, IsVisible = true }) &&
            !WindowEligibility.IsEligible(action with { IsOwnProcess = false, IsVisible = true }), "Native adapters lost the auxiliary exclusion");
        Check(!candidate.HasAppWindowStyle, "Native noactivate fixture unexpectedly forces a taskbar entry");
    }
}

internal static partial class DockSmoke
{
    internal static uint GetWindowThreadProcessIdForTest(nint window, out int pid) => GetWindowThreadProcessId(window, out pid);

    internal static void AuxiliaryDock(string dir)
    {
        var platform = new AuxiliaryPlatform();
        var events = new AuxiliaryEvents();
        var tracker = new WindowTracker(new WindowEnumerator(platform, []), events);
        using var dock = new DockForm(false, new ThemeCatalog(dir), new ProfileStore(dir),
            windowTracker: tracker, appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(),
            connectAudio: signal => new TestAudio { Notify = signal }, powerPlatform: new TestPower(),
            startConnections: () => new ConnectionSession(_ => new FakeAdapters(), signal => new FakeWifi { Notify = signal }));
        var identity = ApplicationIdentity.FromExecutable(@"C:\Apps\brave.exe")!;
        var main = Program.AppCandidate(301, "brave", identity);
        var second = main with { Id = 302, RootId = 302, IsMinimized = true };
        var menu = Program.ShellPopup(303, main.Id);
        platform.Set(main.Id, main, second, menu);
        dock.Show();
        WaitForSearch(() => dock.ApplicationGroups.Groups.Any(g => g.Windows.Count == 2));
        var group = dock.ApplicationGroups.Groups.Single(g => g.Windows.Any(w => w.Id == main.Id));
        Check(group.Count == 2 && group.MinimizedCount == 1 && group.ActiveWindow?.Id == main.Id, "Real group counts/active/minimized state regressed");
        foreach (string theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(dock, theme, true);
            foreach (bool vertical in new[] { false, true })
            {
                dock.SelectAppBarMode(vertical); Application.DoEvents();
                for (int i = 0; i < 12; i++)
                {
                    platform.Set(menu.Id, main, second, menu, menu with { Id = 304, RootId = 304, WindowClass = "#32768" });
                    int before = platform.Reads; events.Emit(WindowSignalKind.Show, menu.Id);
                    WaitForSearch(() => platform.Reads > before && dock.ApplicationGroups.Groups.Single(g => g.Windows.Any(w => w.Id == main.Id)).ActiveWindow?.Id == main.Id);
                    Check(dock.ApplicationGroups.Groups.Sum(g => g.Count) == 2 &&
                        !Descendants(dock).OfType<BarButton>().Any(b => b.Tag is GroupBarItem item && item.Group.Windows.Any(w => w.Id == menu.Id)),
                        "Menu reached dock groups or indicators");
                    platform.Set(second.Id, main, second); events.Emit(WindowSignalKind.Destroy, menu.Id);
                }
                CheckCapsuleRegion(dock, vertical);
            }
        }
        platform.Set(0); events.RequestReconcile();
        WaitForSearch(() => dock.ApplicationGroups.Groups.All(g => g.Count == 0));
        dock.Close();
    }
}
