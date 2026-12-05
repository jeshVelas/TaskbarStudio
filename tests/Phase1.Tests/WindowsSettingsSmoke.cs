using System.Collections.Concurrent;
using System.ComponentModel;
using FloatingDock;
using Personalization;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private sealed class QueuedSettingsWork : TaskScheduler
    {
        private readonly Queue<Task> work = new();
        protected override IEnumerable<Task> GetScheduledTasks() => work.ToArray();
        protected override void QueueTask(Task task) => work.Enqueue(task);
        protected override bool TryExecuteTaskInline(Task task, bool queued) => false;
        internal void RunNext() => TryExecuteTask(work.Dequeue());
    }

    private static readonly string[] SettingsUris = ["ms-settings:", "ms-settings:sound", "ms-settings:network-status", "ms-settings:bluetooth"];
    private static readonly string[] PageNames = ["Configuración general", "Sonido", "Red e Internet", "Bluetooth"];

    internal static void SettingsDispatch()
    {
        var work = new QueuedSettingsWork();
        var requests = new List<string>();
        int error = 0;
        var settings = new WindowsSettings(uri =>
        {
            requests.Add(uri);
            if (error != 0) throw new Win32Exception(error);
        }, work);
        foreach (string invalid in new[] { "", "https://example.invalid", "file:///C:/", "ms-settings:privacy", "ms-settings:sound?x=1" })
            Program.Check(settings.OpenAsync(invalid, default).GetAwaiter().GetResult() == SettingsOpenResult.NotAllowed, "Allowed external URI");
        foreach (string target in SettingsUris)
        {
            var pending = settings.OpenAsync(target, default);
            Program.Check(!pending.IsCompleted && settings.OpenAsync(target, default).Result == SettingsOpenResult.Busy &&
                settings.OpenAsync("ms-settings:", default).Result == SettingsOpenResult.Busy, "Simultaneous dispatch");
            work.RunNext();
            Program.Check(pending.Result == SettingsOpenResult.Submitted, "Allowed target failed");
        }
        Program.Check(requests.SequenceEqual(SettingsUris), "Wrong destinations or duplicate Shell calls");
        foreach (var (code, result) in new[] { (1155, SettingsOpenResult.Unavailable), (1260, SettingsOpenResult.Denied),
            (5, SettingsOpenResult.Denied), (31, SettingsOpenResult.Failed), (0, SettingsOpenResult.Submitted) })
        {
            error = code;
            var pending = settings.OpenAsync(SettingsUris[0], default);
            work.RunNext();
            Program.Check(pending.Result == result, $"Wrong result for Shell error {code}");
        }
    }

    internal static void SettingsSurface(string dir)
    {
        var requests = new ConcurrentQueue<string>();
        int uiThread = Environment.CurrentManagedThreadId;
        bool denied = true;
        var settings = new WindowsSettings(uri =>
        {
            Program.Check(Environment.CurrentManagedThreadId != uiThread, "Settings launch blocked the window thread");
            requests.Enqueue(uri);
            if (denied) throw new Win32Exception(1260);
        });
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(), windowsSettings: settings);
        dock.Show();
        dock.Activate();
        Application.DoEvents();
        if (DockSmoke.GetForegroundWindow() != dock.Handle)
            throw new WindowIntegrationSmoke.DesktopUnavailable(
                "Settings keyboard surface requires an interactively active dock; foreground activation was not forced.");
        var buttons = Descendants(dock).OfType<BarButton>().ToArray();
        var button = buttons.Single(b => b.Name == "system-settings");
        var clock = buttons.Single(b => b.Name == "local-clock");
        var search = buttons.Single(b => b.Name == "document-search");
        var menu = button.ContextMenuStrip!;
        Program.Check(button.AccessibilityObject.Name == "Configuración de Windows" &&
            button.AccessibilityObject.Role == AccessibleRole.PushButton && button.AccessibilityObject.Description!.Contains("Sonido"), "Button accessibility");
        Program.Check(!buttons.Any(b => b.AccessibleName == "Cerrar") &&
            Key(button, Keys.Tab) && clock.Focused, "System zone tab order or close placement");
        button.Focus();
        Key(button, Keys.Space, dispatch: true);
        Program.Check(menu.Visible && menu.Items[0].Selected && Screen.FromControl(button).WorkingArea.Contains(menu.Bounds) &&
            menu.Items.Cast<ToolStripItem>().Select(i => i.AccessibilityObject.Name).SequenceEqual(PageNames), "Floating menu layout, selection or names");
        Program.Check(Key(menu, Keys.Escape) && !menu.Visible && button.Focused, "Escape or focus recovery");
        var dark = button.BackColor;
        Edit(dock, true, dialog =>
        {
            NameProfile(dialog, "&Crear…", "Prueba de sistema");
            SelectTheme(dialog, "minimal-light");
        });
        Program.Check(button.Visible && menu.BackColor == button.BackColor && (SystemInformation.HighContrast || dark != button.BackColor),
            "System menu profile or colors");
        button.Focus();
        Key(button, Keys.Enter, dispatch: true);
        Program.Check(menu.Visible, "Enter did not open menu");
        dock.SelectAppBarMode(true);
        Program.Check(dock.IsAppBarRegistered && !menu.Visible && dock.Bounds.Contains(button.RectangleToScreen(button.ClientRectangle)), "AppBar transition");
        for (int index = 0; index < PageNames.Length; index++)
        {
            button.PerformClick();
            Program.Check(menu.Visible && Screen.FromControl(button).WorkingArea.Contains(menu.Bounds), "AppBar menu out of bounds");
            for (int step = 0; step < index; step++) Key(menu, Keys.Down);
            Program.Check(menu.Items[index].Selected && Key(menu, Keys.Enter), "Keyboard page selection");
            WaitForSearch(() => requests.Count == index + 1 && !menu.Visible);
            if (index == 0)
            {
                WaitForSearch(() => button.AccessibleDescription!.Contains("denegó"));
                denied = false;
            }
            else WaitForSearch(() => button.AccessibleDescription!.Contains("Sonido"));
        }
        Program.Check(requests.SequenceEqual(SettingsUris), "Menu dispatched wrong URI");
        dock.SelectAppBarMode(false);
        clock.PerformClick();
        var calendar = dock.OwnedForms.OfType<CalendarPopup>().Single();
        calendar.Close();
        search.PerformClick();
        dock.OwnedForms.OfType<DocumentSearchForm>().Single().Close();
        button.Focus();
        Program.Check(Key(button, Keys.Escape) && !dock.Visible, "Escape no longer closes the dock without a permanent button");
    }

    internal static void SettingsClose(string dir)
    {
        var work = new QueuedSettingsWork();
        int launches = 0;
        var settings = new WindowsSettings(_ => launches++, work);
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir), windowsSettings: settings);
        dock.Show();
        var button = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "system-settings");
        var menu = button.ContextMenuStrip!;
        button.PerformClick();
        menu.Items[0].PerformClick();
        dock.Close();
        work.RunNext();
        Application.DoEvents();
        Program.Check(launches == 0 && button.IsDisposed && menu.IsDisposed && dock.IsDisposed, "Closed dock sent Settings request or retained controls");
    }
}
