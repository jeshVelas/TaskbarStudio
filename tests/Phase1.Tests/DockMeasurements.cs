using System.Diagnostics;
using AppBarSupport;
using FloatingDock;
using Personalization;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    internal static void MeasureVisual(string directory)
    {
        using var process = Process.GetCurrentProcess();
        void Sample(string phase, double ms)
        {
            process.Refresh();
            Console.WriteLine(FormattableString.Invariant(
                $"{phase},{ms:F1},{process.PrivateMemorySize64 / 1048576d:F2},{process.WorkingSet64 / 1048576d:F2},{DesktopProbe.GetGuiResources(process.Handle, 0)},{DesktopProbe.GetGuiResources(process.Handle, 1)}"));
        }

        Console.WriteLine("phase,ms,private_MiB,ws_MiB,gdi,user");
        for (int cycle = 1; cycle <= 3; cycle++)
        {
            var clock = Stopwatch.StartNew();
            using var dock = CreateIsolatedDock(false, new ThemeCatalog(directory), new ProfileStore(directory));
            dock.Show();
            dock.Update();
            Sample($"open-{cycle}", clock.Elapsed.TotalMilliseconds);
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
