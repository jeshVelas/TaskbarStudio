using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using AppBarSupport;
using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private static void TraySetting(DockForm dock, bool enabled, bool accept = true) =>
        Edit(dock, accept, dialog => Descendants(dialog).OfType<CheckBox>().Single(c => c.Name == "show-tray-icon").Checked = enabled);

    internal static void TrayPreference(string dir)
    {
        var store = new ProfileStore(dir);
        Check(!store.BeginEdit().ShowTrayIcon && !Directory.EnumerateFileSystemEntries(dir).Any(), "Default must not write on read");
        var catalog = Path.Combine(dir, "TaskbarStudio", "Profiles", "profiles.json");
        Directory.CreateDirectory(Path.GetDirectoryName(catalog)!);
        File.WriteAllText(catalog, """{"version":1,"activeId":"default","profiles":[{"version":1,"id":"default","themeId":"minimal-light"}]}""");
        var stale = store.BeginEdit();
        var edit = store.BeginEdit();
        Check(!edit.ShowTrayIcon && edit.Selected.ThemeId == "minimal-light", "Legacy catalog");
        edit.ShowTrayIcon = true;
        store.Apply(edit);
        bool rejected = false;
        try { store.Apply(stale); } catch (IOException) { rejected = true; }
        Check(rejected && new ProfileStore(dir).BeginEdit().ShowTrayIcon, "Stale draft overwrote tray choice");
    }

    internal static void TraySurface(string dir)
    {
        var store = new ProfileStore(dir);
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), store);
        dock.Show();
        Application.DoEvents();
        Check(dock.TrayIcon == null, "Unexpected tray icon at startup");
        TraySetting(dock, true, accept: false);
        Check(dock.TrayIcon == null && !store.BeginEdit().ShowTrayIcon, "Cancel enabled the icon");
        TraySetting(dock, true);
        var tray = dock.TrayIcon!;
        var menu = tray.Menu;
        var handle = dock.Handle;
        Check(menu.Items.Cast<ToolStripItem>().Select(i => i.AccessibilityObject.Name)
            .SequenceEqual(["Mostrar dock", "Ocultar dock", "Salir de Taskbar Studio"]), "Accessible tray commands");
        Edit(dock, true, dialog => { NameProfile(dialog, "&Crear…", "Prueba bandeja"); SelectTheme(dialog, "minimal-light"); });
        Check(dock.TrayIcon == tray && store.BeginEdit().ShowTrayIcon, "Profile or theme replaced icon");
        menu.Show(dock.Location);
        Check(menu.Items[0].Selected && Key(menu, Keys.Escape) && !menu.Visible && dock.Visible, "Escape from tray menu");
        menu.Show(dock.Location);
        Check(Key(menu, Keys.Down) && menu.Items[1].Selected && Key(menu, Keys.Enter) && !dock.Visible && !dock.IsDisposed,
            "Keyboard hide");
        menu.Show(Cursor.Position);
        Check(!menu.Items[1].Enabled && Key(menu, Keys.Enter) && dock.Visible && dock.Handle == handle &&
            dock.ContainsFocus, "Recover existing dock and keyboard focus");
        var search = Descendants(dock).OfType<Button>().Single(b => b.Name == "document-search");
        search.PerformClick();
        var searchForm = dock.OwnedForms.OfType<DocumentSearchForm>().Single();
        menu.Show(Cursor.Position);
        Check(Key(menu, Keys.Down) && Key(menu, Keys.Enter), "Hide with search open");
        Check(!dock.Visible && searchForm.IsDisposed, "Orphaned search form");
        menu.Items[0].PerformClick();
        Descendants(dock).OfType<Button>().Single(b => b.Name == "local-clock").PerformClick();
        var calendar = dock.OwnedForms.OfType<CalendarPopup>().Single();
        menu.Items[1].PerformClick();
        Check(!dock.Visible && calendar.IsDisposed, "Orphaned calendar");
        menu.Items[0].PerformClick();
        TraySetting(dock, false);
        Check(dock.Visible && dock.TrayIcon == null && menu.IsDisposed && !store.BeginEdit().ShowTrayIcon, "Disable and release");
        dock.Close();
        Check(dock.IsDisposed, "Normal close after disabling icon");
    }

    internal static void TrayExitFromSettings(string dir)
    {
        var store = new ProfileStore(dir);
        var edit = store.BeginEdit();
        edit.ShowTrayIcon = true;
        store.Apply(edit);
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), store);
        dock.Show();
        Application.DoEvents();
        var menu = dock.TrayIcon!.Menu;
        dock.BeginInvoke(() =>
        {
            var dialog = dock.OwnedForms.OfType<ThemeSettings>().Single();
            menu.Show(Cursor.Position);
            Check(!menu.Items[1].Enabled && menu.Items[2].Enabled, "Modal tray commands");
            menu.Items[2].PerformClick();
            Check(dialog.IsDisposed || !dialog.Visible || dialog.DialogResult != DialogResult.None,
                "Tray exit left the modal settings dialog running");
        });
        dock.ContextMenuStrip!.Items[0].PerformClick();
        Check(dock.IsDisposed && menu.IsDisposed, "Exit with settings open");
    }

    internal static void TrayAppBar(string dir)
    {
        var store = new ProfileStore(dir);
        var edit = store.BeginEdit();
        edit.ShowTrayIcon = true;
        store.Apply(edit);
        var platform = new DockPositionModeTests.FakeAppBarPlatform();
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), store, appBarPlatform: platform);
        Exception? failure = null;
        dock.Shown += (_, _) => dock.BeginInvoke(() =>
        {
            try
            {
                var tray = dock.TrayIcon!;
                var menu = tray.Menu;
                for (int i = 0; i < 4; i++)
                {
                    dock.SelectAppBarMode(true);
                    menu.Items[1].PerformClick();
                    Check(!dock.Visible && !dock.IsAppBarRegistered && platform.RegisterCount == platform.RemoveCount, "Hidden lease");
                    menu.Items[0].PerformClick();
                    Check(dock.Visible && dock.IsAppBarRegistered && Screen.FromHandle(dock.Handle).Bounds.Contains(dock.Bounds),
                        "AppBar restore or geometry");
                    dock.SelectAppBarMode(false);
                    Check(dock.TrayIcon == tray, "Mode changes replaced icon");
                }
                dock.SelectAppBarMode(true);
                platform.AcceptRemoval = false;
                menu.Items[1].PerformClick();
                Check(dock.Visible && dock.IsAppBarRegistered, "Failed removal hid reservation");
                platform.AcceptRemoval = true;
                menu.Items[1].PerformClick();
                platform.AcceptRegistration = false;
                menu.Items[0].PerformClick();
                Check(dock.Visible && !dock.IsAppBarRegistered && dock.AppBarStatus.Contains("flotante"), "Failed recovery");
                platform.AcceptRegistration = true;
                dock.SelectAppBarMode(true);
                var before = platform.RemoveCount;
                SendMessageW(dock.Handle, RegisterWindowMessageW("TaskbarCreated"), 0, 0);
                Check(dock.IsAppBarRegistered && platform.RemoveCount == before + 1 && dock.TrayIcon == tray, "Renew visible AppBar");
                menu.Items[2].PerformClick();
                Check(menu.IsDisposed && dock.TrayIcon == null && platform.RemoveCount == before + 2, "Exit from AppBar");
            }
            catch (Exception ex) { failure = ex; platform.AcceptRemoval = true; dock.Close(); }
        });
        Application.Run(dock);
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        Check(dock.IsDisposed && !Application.MessageLoop, "Exit left the message loop running");
    }

    // .NET 10.0.15 test adapter. Address only this process's NotifyIcon, never broadcast or inspect Explorer.
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegisterWindowMessageW(string message);

    [StructLayout(LayoutKind.Sequential, Size = 976)] // Full x64 NOTIFYICONDATAW, unused fields zero.
    private struct TrayIconData { public uint Size; public nint Window; public uint Id; }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern bool Shell_NotifyIconW(uint command, ref TrayIconData data);

    internal static void TrayShell(string dir)
    {
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir));
        dock.Show();
        TraySetting(dock, true);
        var tray = dock.TrayIcon!;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var icon = (NotifyIcon)typeof(DockTrayIcon).GetField("notification", flags)!.GetValue(tray)!;
        var window = (NativeWindow)typeof(NotifyIcon).GetField("_window", flags)!.GetValue(icon)!;
        var data = new TrayIconData { Size = (uint)Marshal.SizeOf<TrayIconData>(), Window = window.Handle,
            Id = (uint)typeof(NotifyIcon).GetField("_id", flags)!.GetValue(icon)! };
        int message = RegisterWindowMessageW("TaskbarCreated");
        Check(message != 0 && data.Window != 0 && icon.Text == "Taskbar Studio", "Own icon identity or tooltip");
        var originalArea = Win32AppBarPlatform.ReadWorkArea();
        dock.Location = originalArea.Location;
        dock.SelectAppBarMode(true);
        var reserved = Win32AppBarPlatform.ReadWorkArea();
        Check(dock.IsAppBarRegistered && reserved.Left > originalArea.Left, "Live AppBar reservation");
        tray.Menu.Items[1].PerformClick();
        Check(!dock.Visible && !dock.IsAppBarRegistered && Win32AppBarPlatform.ReadWorkArea() == originalArea,
            "Hidden AppBar retained live work area");
        for (int i = 0; i < 2; i++)
        {
            Check(Shell_NotifyIconW(2, ref data), "Shell did not remove the known test icon");
            Check(!Shell_NotifyIconW(1, ref data), "Removed test registration still exists");
            SendMessageW(data.Window, message, 0, 0);
            Check(Shell_NotifyIconW(1, ref data) && dock.TrayIcon == tray && !dock.Visible,
                "Targeted recreation failed to restore the same registration or changed dock state");
        }
        bool disposed = false;
        icon.Disposed += (_, _) => disposed = true;
        tray.Menu.Items[0].PerformClick();
        Check(dock.Visible && dock.IsAppBarRegistered && Win32AppBarPlatform.ReadWorkArea() == reserved, "Live restore after simulated loss");
        tray.Menu.Items[1].PerformClick();
        tray.Menu.Items[2].PerformClick();
        Check(dock.IsDisposed && disposed && tray.Menu.IsDisposed && !Shell_NotifyIconW(1, ref data)
            && Win32AppBarPlatform.ReadWorkArea() == originalArea, "Hidden exit left Shell resources");
    }

    internal static void MeasureTray(string dir)
    {
        using var process = Process.GetCurrentProcess();
        using var dock = new DockForm(false, new ThemeCatalog(dir), new ProfileStore(dir));
        Exception? failure = null;
        dock.Shown += async (_, _) =>
        {
            try
            {
                foreach (bool enabled in new[] { false, true, false })
                {
                    TraySetting(dock, enabled);
                    await Task.Delay(1500);
                    process.Refresh();
                    var start = process.TotalProcessorTime;
                    var watch = Stopwatch.StartNew();
                    await Task.Delay(3000);
                    process.Refresh();
                    double ms = (process.TotalProcessorTime - start).TotalMilliseconds;
                    Console.WriteLine(FormattableString.Invariant(
                        $"tray={enabled} interval_ms={watch.Elapsed.TotalMilliseconds:F0} cpu_ms={ms:F1} ws_MiB={process.WorkingSet64 / 1048576d:F2} private_MiB={process.PrivateMemorySize64 / 1048576d:F2}"));
                }
            }
            catch (Exception ex) { failure = ex; }
            finally { dock.Close(); }
        };
        Application.Run(dock);
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
