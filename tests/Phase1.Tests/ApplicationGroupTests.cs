using FloatingDock;
using ApplicationGrouping;
using Personalization;
using WindowTracking;
using ApplicationIdentity = WindowTracking.ApplicationIdentity;

namespace Phase1.Tests;

internal static partial class Program
{
    private static void TestApplicationGroups()
    {
        var catalog = LauncherItem.BuiltIns.OfType<LauncherItem>().ToArray();
        var note = catalog.Single(item => item.Icon == DockIcon.Notepad);
        var calc = catalog.Single(item => item.Icon == DockIcon.Calculator);
        var editor = ApplicationIdentity.FromExecutable(@"C:\Apps\Tools\editor.exe")!;
        var pinned = Profile.Default() with { Shortcuts = new(true, false, false) };
        var theme = ThemeCatalog.Default;
        ApplicationGroups Model()
        {
            var model = new ApplicationGroups(catalog);
            model.SetProfile(pinned, theme);
            return model;
        }
        static TrackedWindow Window(int hwnd, ApplicationIdentity? id) =>
            new(hwnd, "Document", 100 + hwnd, "editor", false, false, (uint)hwnd, id) { Lifetime = hwnd };
        var w1 = Window(1, editor);
        var w2 = Window(2, editor);
        var n1 = Window(1, ApplicationIdentity.FromExecutable(note.Target));
        var n2 = Window(2, ApplicationIdentity.FromAppId(note.AppId));

        Test("Pinned launcher with no windows", _ =>
        {
            using var model = Model();
            var group = model.Groups.Single();
            Check(group.IsPinned && group.Launcher!.Id == note.Id && group.Count == 0 &&
                group.ActiveWindow == null && group.MinimizedCount == 0, "Empty pin");
        });
        Test("One window joins its pin", _ =>
        {
            using var model = Model();
            var group = model.Groups.Single();
            model.Reconcile(new(1, [n1]));
            Check(model.Groups.Single() == group && group.Windows.Single() == n1, "Pin duplicated");
        });
        Test("Legacy executable and packaged window match the same pin across processes", _ =>
        {
            using var model = Model();
            model.Reconcile(new(1, [n1, n2 with { Title = "Another document" }]));
            Check(model.Groups.Single().Count == 2 && model.Groups.Single().IsPinned, "Split application");
        });
        Test("Unpinned windows with the same normalized path form a temporary group", _ =>
        {
            using var model = Model();
            var normalized = ApplicationIdentity.FromExecutable(@"c:/Apps/Tools/../Tools/editor.exe");
            model.Reconcile(new(1, [w1, w2 with { Application = normalized }]));
            var group = model.Groups.Single(g => !g.IsPinned);
            Check(group.Count == 2 && group.Key.Application == editor && group.Icon.Window == w1.Instance, "Temporary group/icon");
        });
        Test("Same name and title with different paths or explicit IDs stay separate", _ =>
        {
            using var model = Model();
            var other = ApplicationIdentity.FromExecutable(@"C:\Other\editor.exe");
            var firstMode = WindowApplicationIdentity.Direct("Suite.One", null, editor.Value, "Window");
            var secondMode = WindowApplicationIdentity.Direct("Suite.Two", null, editor.Value, "Window");
            model.Reconcile(new(1, [w1, w2 with { Application = other }, Window(3, firstMode), Window(4, secondMode)]));
            Check(model.Groups.Count(g => !g.IsPinned && g.Count == 1) == 4, "Superficial match");
        });
        Test("Missing identity and shared hosts stay per window", _ =>
        {
            using var model = Model();
            Check(ApplicationIdentity.FromExecutable("editor.exe") == null &&
                WindowApplicationIdentity.Direct(null, null, @"C:\Runtime\dotnet.exe", "Window") == null, "Weak executable");
            model.Reconcile(new(1, [Window(1, null), Window(2, null) with { ProcessId = 101 }]));
            Check(model.Groups.Count(g => g.Key.SeparateWindow.HasValue && g.Count == 1) == 2, "Unknowns merged");
        });
        Test("Hosted frames use unambiguous full application IDs", _ =>
        {
            using var model = Model();
            var hosted = WindowApplicationIdentity.Hosted(null, [calc.AppId, calc.AppId]);
            var direct = WindowApplicationIdentity.Direct(null, calc.AppId, @"C:\Package\calc.exe", "Window");
            Check(hosted != null && hosted == direct && WindowApplicationIdentity.Hosted(calc.AppId, []) == direct, "Frame identity");
            var other = calc.AppId!.Split('!')[0] + "!Other";
            Check(WindowApplicationIdentity.IsSystemFrame(Path.Combine(Environment.SystemDirectory, "ApplicationFrameHost.exe"), "ApplicationFrameWindow") &&
                !WindowApplicationIdentity.IsSystemFrame(@"C:\Other\ApplicationFrameHost.exe", "ApplicationFrameWindow") &&
                WindowApplicationIdentity.Direct(null, null, editor.Value, "ApplicationFrameWindow") == null,
                "A class or host basename was enough to attribute a foreign child");
            Check(WindowApplicationIdentity.Hosted(calc.AppId, [other]) == null &&
                WindowApplicationIdentity.Hosted(null, [calc.AppId, other]) == null &&
                WindowApplicationIdentity.Hosted(null, [calc.AppId, null]) == null &&
                WindowApplicationIdentity.Hosted(null, []) == null &&
                WindowApplicationIdentity.Direct(null, null, @"C:\Windows\System32\ApplicationFrameHost.exe", "Window") == null,
                "Unresolved frame fell back to the host or a family");
            model.SetProfile(Profile.Default(), theme);
            model.Reconcile(new(1, [Window(1, hosted), Window(2, direct), Window(3, ApplicationIdentity.FromAppId(other))]));
            Check(model.Groups.Single(g => g.Launcher?.Id == calc.Id).Count == 2 &&
                model.Groups.Single(g => !g.IsPinned).Count == 1, "Package entries merged");
        });
        Test("Opening and closing retains siblings and removes only empty temporary groups", _ =>
        {
            using var model = Model();
            model.Reconcile(new(1, [w1, w2, Window(3, n1.Application)]));
            var group = model.Groups.Single(g => !g.IsPinned);
            model.Reconcile(new(2, [w2]));
            Check(model.Groups.Contains(group) && group.Windows.Single() == w2, "Closed sibling");
            model.Reconcile(new(3, []));
            Check(model.Groups.Single().IsPinned && model.Groups.Single().Count == 0, "Last close");
        });
        Test("Focus moves without replacing existing group or unaffected members", _ =>
        {
            using var model = Model();
            var extra = Window(3, editor);
            model.Reconcile(new(1, [w1 with { IsActive = true }, w2, extra]));
            var group = model.Groups.Single(g => !g.IsPinned);
            model.Reconcile(new(2, [w1, w2 with { IsActive = true }, extra with { }]));
            Check(model.Groups.Contains(group) && group.ActiveWindow!.Instance == w2.Instance &&
                ReferenceEquals(extra, group.Windows.Single(w => w.Id == 3)), "Focus rebuilt members");
        });
        Test("Minimized counts follow each window", _ =>
        {
            using var model = Model();
            var minimized = n1 with { IsMinimized = true };
            model.Reconcile(new(1, [minimized, n2]));
            var group = model.Groups.Single();
            Check(group.MinimizedCount == 1, "Single minimized");
            model.Reconcile(new(2, [minimized, n2 with { IsMinimized = true }]));
            Check(group.MinimizedCount == 2 && group.Windows.All(w => w.IsMinimized), "All minimized");
            model.Reconcile(new(3, [n1, n2]));
            Check(group.MinimizedCount == 0, "Restore");
        });
        Test("Profile switching pins and unpins existing groups", _ =>
        {
            using var model = Model();
            model.Reconcile(new(1, [n1, n2]));
            var group = model.Groups.Single();
            model.SetProfile(pinned with { Shortcuts = new(false, true, false) }, theme);
            Check(!group.IsPinned && group.Count == 2 && model.Groups.Single(g => g.IsPinned).Launcher!.Id == calc.Id, "Switch");
            model.SetProfile(pinned, theme);
            Check(model.Groups.Single() == group && group.IsPinned, "Repin");
        });
        Test("Tracker gives reused HWNDs distinct lifetimes", _ =>
        {
            var platform = new FakeWindowPlatform();
            var source = new FakeWindowEventSource();
            using var tracker = new WindowTracker(new WindowEnumerator(platform, []), source);
            using var model = Model();
            var candidate = Candidate(7, "Doc", false) with { Application = editor, ThreadId = 8 };
            tracker.Start();
            WindowSnapshot Put(params WindowCandidate[] candidates)
            {
                platform.Set(candidates, 0);
                tracker.Reconcile();
                WaitUntil(() => tracker.SnapshotAfter(model.Revision) != null, "Snapshot timeout");
                var snapshot = tracker.SnapshotAfter(model.Revision)!;
                model.Reconcile(snapshot);
                return snapshot;
            }
            var original = Put(candidate).Windows.Single();
            var renamed = Put(candidate with { Title = "Saved" }).Windows.Single();
            Check(original.Instance == renamed.Instance, "Title changed the lifetime");
            var replaced = Put(candidate with { ThreadId = 9 }).Windows.Single();
            Check(replaced.Lifetime != original.Lifetime && model.Groups.Single(g => !g.IsPinned).Count == 1, "Reused thread");
            Put();
            var reopened = Put(candidate).Windows.Single();
            Check(reopened.Lifetime != original.Lifetime && reopened.Application == editor, "Reopened HWND");
            var newOwner = Put(candidate with { ProcessId = 888, Application = n1.Application }).Windows.Single();
            Check(newOwner.Instance != reopened.Instance && model.Groups.Single().IsPinned, "Reused PID/handle mapping");
        });
        Test("Duplicate and out-of-order snapshots cannot resurrect closed windows", _ =>
        {
            using var model = Model();
            model.Reconcile(new(4, [w1, w1, w2]));
            model.Reconcile(new(6, [w2]));
            model.Reconcile(new(5, [w1, w2]));
            model.Reconcile(new(6, [w1]));
            Check(model.Groups.Single(g => !g.IsPinned).Windows.Single() == w2 && model.Revision == 6, "Stale publication");
        });
        Test("Pinned custom icon survives focus, close and profile changes", _ =>
        {
            using var model = Model();
            var custom = pinned with { Icons = new(Notepad: new string('a', 64)) };
            var styled = theme with { Icons = new(Notepad: "theme-note") };
            model.SetProfile(custom, styled);
            model.Reconcile(new(1, [n1 with { IsActive = true }]));
            var icon = model.Groups.Single().Icon;
            Check(icon.ProfileIcon == custom.Icons.Notepad && icon.ThemeIcon == "theme-note" &&
                icon.BuiltIn == DockIcon.Notepad && icon.Window == null, "Icon priorities");
            model.SetProfile(custom with { Shortcuts = new(false, true, false) }, styled);
            Check(model.Groups.Single(g => !g.IsPinned).Icon == (icon with { Window = n1.Instance }),
                "Hidden launcher lost the profile override");
            model.Reconcile(new(2, []));
            model.SetProfile(pinned, theme);
            model.SetProfile(custom, styled);
            Check(model.Groups.Single().Icon == icon, "Lost profile icon");
        });
        Test("Disposal clears windows and rejects late state updates", _ =>
        {
            using var model = Model();
            model.Reconcile(new(1, [w1, n2]));
            var groups = model.Groups.ToArray();
            model.Dispose();
            Check(model.Groups.Count == 0 && groups.All(g => g.Count == 0 && g.Launcher == null), "Retained titles or pins");
            try { model.Reconcile(new(2, [w1])); }
            catch (ObjectDisposedException) { return; }
            throw new Exception("Accepted a late update");
        });
    }

    // Opt-in, read-only. Only report aggregate counts and built-in IDs, never window titles or paths.
    private static void ObserveDesktopGroups()
    {
        using var groups = new ApplicationGroups(LauncherItem.BuiltIns.OfType<IGroupLauncher>());
        groups.SetProfile(Profile.Default(), ThemeCatalog.Default);
        var windows = new WindowEnumerator().Enumerate();
        groups.Reconcile(new(1, windows));
        foreach (var group in groups.Groups.Where(group => group.IsPinned))
            Console.WriteLine($"{group.Launcher!.Id}: {group.Count}");
        Console.WriteLine($"Windows={windows.Count} identified={windows.Count(w => w.Application != null)} groups={groups.Groups.Count}");
        Check(groups.Groups.Sum(g => g.Count) == windows.Count, "Lost windows in native snapshot");
    }
}
