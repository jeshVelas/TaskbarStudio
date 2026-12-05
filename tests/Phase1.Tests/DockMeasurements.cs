using System.Diagnostics;
using AppBarSupport;
using FloatingDock;
using Personalization;
using WindowTracking;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    internal static void MeasureVisual(string directory)
    {
        using var process = Process.GetCurrentProcess();
        void Sample(string phase, double ms, double cpuPercent = double.NaN)
        {
            process.Refresh();
            Console.WriteLine(FormattableString.Invariant(
                $"{phase},{ms:F1},{(double.IsNaN(cpuPercent) ? "" : cpuPercent.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))},{process.PrivateMemorySize64 / 1048576d:F2},{process.WorkingSet64 / 1048576d:F2},{process.Threads.Count},{process.HandleCount},{DesktopProbe.GetGuiResources(process.Handle, 0)},{DesktopProbe.GetGuiResources(process.Handle, 1)}"));
        }

        double SampleIdleCpu()
        {
            process.Refresh();
            var cpu = process.TotalProcessorTime;
            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < TimeSpan.FromSeconds(1))
            {
                Application.DoEvents();
                Thread.Sleep(25);
            }
            process.Refresh();
            return 100 * (process.TotalProcessorTime - cpu).TotalMilliseconds /
                (elapsed.Elapsed.TotalMilliseconds * Environment.ProcessorCount);
        }

        Console.WriteLine("phase,ms,cpu_pct,private_MiB,ws_MiB,threads,handles,gdi,user");
        for (int cycle = 1; cycle <= 3; cycle++)
        {
            var clock = Stopwatch.StartNew();
            using var dock = CreateIsolatedDock(false, new ThemeCatalog(directory), new ProfileStore(directory));
            dock.Show();
            dock.Update();
            Sample($"open-{cycle}", clock.Elapsed.TotalMilliseconds);
            Sample($"idle-{cycle}", 1000, SampleIdleCpu());
            clock.Restart();
            for (int i = 0; i < 6; i++)
                Select(dock, i % 2 == 0 ? "minimal-light" : ThemeCatalog.DefaultId, true);
            Sample($"themes-{cycle}", clock.Elapsed.TotalMilliseconds);
            clock.Restart();
            dock.Close();
            Application.DoEvents();
            Sample($"close-{cycle}", clock.Elapsed.TotalMilliseconds);
        }
    }

    // Opt-in interactive run. The real dock and the measuring code share this process.
    internal static void MeasureProfileAppBar(string directory)
    {
        string desktop = DesktopProbe.Snapshot();
        Rectangle originalArea = Win32AppBarPlatform.ReadWorkArea();
        using var process = Process.GetCurrentProcess();
        var profiles = new ProfileStore(directory);
        using var dock = new DockForm(false, new ThemeCatalog(directory), profiles);
        Exception? failure = null;

        async Task Sample(string label, Action? operation = null)
        {
            process.Refresh();
            var cpu = process.TotalProcessorTime;
            var clock = Stopwatch.StartNew();
            operation?.Invoke();
            double operationMs = clock.Elapsed.TotalMilliseconds;
            await Task.Delay(1000);
            process.Refresh();
            double elapsed = clock.Elapsed.TotalMilliseconds;
            double percent = 100 * (process.TotalProcessorTime - cpu).TotalMilliseconds / (elapsed * Environment.ProcessorCount);
            Console.WriteLine(FormattableString.Invariant(
                $"{label},{operationMs:F1},{elapsed:F1},{percent:F3},{process.WorkingSet64 / 1048576d:F2},{process.PrivateMemorySize64 / 1048576d:F2},{process.Threads.Count},{process.HandleCount},{DesktopProbe.GetGuiResources(process.Handle, 0)},{DesktopProbe.GetGuiResources(process.Handle, 1)}"));
        }

        dock.Shown += async (_, _) =>
        {
            try
            {
                await Task.Delay(2000);
                Console.WriteLine("scenario,operation_ms,interval_ms,cpu_pct,ws_MiB,private_MiB,threads,handles,gdi,user");
                await Sample("D-profile-light", () => Edit(dock, true, dialog =>
                {
                    NameProfile(dialog, "&Crear…", "Medición");
                    SelectTheme(dialog, "minimal-light");
                }));
                Program.Check(profiles.LoadActive().ThemeId == "minimal-light", "Profile was not applied");
                await Sample("D-dark", () => Select(dock, ThemeCatalog.DefaultId, true));
                Program.Check(profiles.LoadActive().ThemeId == ThemeCatalog.DefaultId, "Theme was not applied");
                await Sample("E-register", () => dock.SelectAppBarMode(true));
                string registeredDesktop = DesktopProbe.Snapshot();
                Console.WriteLine("Desktop registered: " + registeredDesktop);
                var reserved = Win32AppBarPlatform.ReadWorkArea();
                Program.Check(dock.IsAppBarRegistered && reserved.Left > originalArea.Left &&
                    reserved.Right == originalArea.Right && reserved.Top == originalArea.Top && reserved.Bottom == originalArea.Bottom,
                    "Left Shell reservation not observed on primary display");
                for (int i = 1; i <= 3; i++) await Sample($"F{i}");
                await Sample("E-remove", () => dock.SelectAppBarMode(false));
                Program.Check(!dock.IsAppBarRegistered && Win32AppBarPlatform.ReadWorkArea() == originalArea &&
                    DesktopProbe.Snapshot() == desktop, "Work area was not restored");
            }
            catch (Exception ex) { failure = ex; }
            finally { dock.Close(); }
        };
        Console.WriteLine("Desktop initial: " + desktop);
        Application.Run(dock);
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        Program.Check(DesktopProbe.Snapshot() == desktop, "Desktop changed after close");
    }
}

internal static partial class WindowIntegrationSmoke
{
    internal static void MeasureGroupPicker(string directory)
    {
        var launcher = new TestLauncher();
        var platform = new FakePlatform();
        var source = new FakeSource();
        using var tracker = new WindowTracker(new WindowEnumerator(platform, []), source);
        using var dock = new DockForm(false, new ThemeCatalog(directory), new ProfileStore(directory), [launcher],
            tracker, new FakeActions(), new DockPositionModeTests.FakeAppBarPlatform());
        dock.Show();
        WaitFor(() => source.Started.IsSet, "Tracker startup");
        var tile = Descendants(dock).OfType<BarButton>().Single(b => b.Name == launcher.Id);
        var first = Candidate(0x721, "Uno", 721, false);
        var second = Candidate(0x722, "Dos", 722, true);
        platform.Set([first, second], first.Id);
        source.RequestReconcile();
        WaitFor(() => tile.OpenWindowCount == 2, "Two-window group");
        var menu = tile.ContextMenuStrip!;
        for (int cycle = 1; cycle <= 3; cycle++)
        {
            var clock = Stopwatch.StartNew();
            tile.PerformClick();
            menu.Update();
            clock.Stop();
            Program.Check(menu.Visible && menu.Items.Count == 2, "Group picker did not open");
            Console.WriteLine(FormattableString.Invariant($"picker-{cycle},{clock.Elapsed.TotalMilliseconds:F1}"));
            menu.Close();
        }
        dock.Close();
    }
}
