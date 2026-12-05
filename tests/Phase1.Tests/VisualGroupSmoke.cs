using ApplicationGrouping;
using FloatingDock;
using Personalization;
using WindowTracking;

namespace Phase1.Tests;

internal static partial class WindowIntegrationSmoke
{
    private sealed class TestLauncher : IBarItem, IGroupLauncher
    {
        public string Id => "owned-launcher";
        public string Label => "Aplicación de prueba";
        public string Target => @"C:\Apps\Test.exe";
        public string? AppId => null;
        public DockIcon Icon => DockIcon.Notepad;
        public int Launches { get; private set; }
        public bool IsVisible(Profile profile) => profile.Shortcuts.Notepad;
        public Bitmap CreateIcon(IconRenderer renderer, Profile profile, Theme theme, int size) =>
            renderer.Render(Icon, profile, theme, size);
        public void Activate() => Launches++;
    }

    internal static void PinnedGroups(string dir)
    {
        var launcher = new TestLauncher();
        var platform = new FakePlatform();
        var source = new FakeSource();
        var actions = new FakeActions();
        var shell = new DockPositionModeTests.FakeAppBarPlatform();
        var profiles = new ProfileStore(dir);
        var draft = profiles.BeginEdit();
        draft.SetIcon(DockIcon.Notepad, IconImage.Decode(Program.SamplePng(Color.Magenta), ico: false));
        profiles.Apply(draft);
        using var tracker = new WindowTracker(new WindowEnumerator(platform, []), source);
        using var dock = new DockForm(false, new ThemeCatalog(dir), profiles, [launcher], tracker, actions, shell);
        dock.Show();
        WaitFor(() => source.Started.IsSet, "Tracker did not start");
        var tile = Descendants(dock).OfType<BarButton>().Single(b => b.Name == launcher.Id);
        var restingSurface = tile.BackColor;
        var divider = Descendants(dock).Single(c => c.Name == "open-windows-divider");
        Program.Check(!divider.Visible && tile.Text.Length == 0 && tile.AccessibleName == launcher.Label &&
            tile.WindowVisualState == DockWindowVisualState.Closed,
            "Empty pinned group should use a compact tile with an accessible name");
        tile.PerformClick();
        Program.Check(launcher.Launches == 1 && tile.OpenWindowCount == 0, "Empty pin did not invoke launcher");
        var first = Candidate(0x721, "Primera", 721, false);
        var second = Candidate(0x722, "Documento & " + new string('x', 600), 722, true);
        var third = Candidate(0x723, "", 723, false) with { HasAppWindowStyle = true };
        void Set(nint active, params WindowCandidate[] members)
        {
            platform.Set(members, active);
            source.RequestReconcile();
        }
        Set(first.Id, first);
        WaitFor(() => tile.OpenWindowCount == 1 && tile.IsActiveWindow, "Single active pinned window");
        Program.Check(tile.BackColor == restingSurface && tile.OutlineColor == tile.BackColor && tile.IsActiveWindow &&
            tile.WindowVisualState == DockWindowVisualState.Active,
            "Active group must use only the active indicator and retain the compact surface");
        Set(0, first);
        WaitFor(() => !tile.IsActiveWindow && tile.OpenWindowCount == 1, "Inactive open pin");
        Program.Check(tile.BackColor == restingSurface && !tile.IsMinimizedWindow && tile.OutlineColor == tile.BackColor &&
            tile.WindowVisualState == DockWindowVisualState.Open,
            "Open inactive pin must use only the background-open indicator");
        Set(0, second);
        WaitFor(() => tile.IsMinimizedWindow, "Minimized pin");
        Program.Check(tile.BackColor == restingSurface && !tile.IsActiveWindow && tile.OutlineColor == tile.BackColor &&
            tile.WindowVisualState == DockWindowVisualState.Minimized,
            "Minimized pin must use only the subdued minimized indicator");
        DockSmoke.Edit(dock, true, dialog =>
            Descendants(dialog).OfType<ComboBox>().Single(c => c.AccessibleName == "Tema activo").SelectedItem =
                Descendants(dialog).OfType<ComboBox>().Single(c => c.AccessibleName == "Tema activo").Items
                    .Cast<Personalization.Theme>().Single(theme => theme.Id == "minimal-light"));
        Program.Check(tile.IsMinimizedWindow && tile.OutlineColor == tile.BackColor &&
            tile.WindowVisualState == DockWindowVisualState.Minimized,
            "Minimal Light must retain a subdued minimized state without a permanent outline");
        Set(first.Id, first);
        WaitFor(() => tile.IsActiveWindow && !tile.IsMinimizedWindow, "Restored pin");
        tile.PerformClick();
        WaitFor(() => actions.Activated.Count == 1, "Single pin did not activate a window");
        Program.Check(launcher.Launches == 1 && WindowButtons(dock).Length == 0, "Pin duplicated or relaunched");
        var icon = tile.Image!;
        Set(first.Id, first, second, third);
        WaitFor(() => tile.OpenWindowCount == 3, "Pinned count after opening windows");
        Program.Check(Program.Center(tile.Image!) == Color.Magenta.ToArgb() && tile.Image == icon &&
            tile.WindowVisualState == DockWindowVisualState.Active && tile.AccessibleDescription!.Contains("1 minimizada"),
            "Custom icon or active group with minimized members");
        Set(0, first, second, third);
        WaitFor(() => tile.WindowVisualState == DockWindowVisualState.Open, "Mixed group did not resolve to background-open");
        Program.Check(!tile.IsActiveWindow && !tile.IsMinimizedWindow,
            "A group with minimized and nonminimized windows must show one open indicator");
        Set(second.Id, first, second, third);
        WaitFor(() => tile.WindowVisualState == DockWindowVisualState.Open,
            "A stale active flag on a minimized member must not mark the whole group active");
        Set(first.Id, first, second, third);
        WaitFor(() => tile.WindowVisualState == DockWindowVisualState.Active, "Active group state was not restored");
        var menu = tile.ContextMenuStrip!;
        tile.Focus();
        Program.Check(DockSmoke.Key(tile, Keys.Enter) && menu.Visible, "Enter did not open the selector");
        var entries = menu.Items.OfType<ToolStripMenuItem>().ToArray();
        Program.Check(entries.Length == 3 && entries[0].Checked && entries[1].Text!.Contains('…') &&
            entries[1].AccessibleName!.Contains(second.Title) && entries[2].Text!.Contains("Ventana sin título"),
            "Selector labels, active member or title truncation");
        Program.Check(DockSmoke.Key(menu, Keys.Down) && entries[1].Selected &&
            DockSmoke.Key(menu, Keys.Enter), "Keyboard selection");
        WaitFor(() => actions.Activated.Count == 2, "Keyboard action did not reach WindowActions");
        Program.Check(actions.Activated.Last().Instance == tracker.Snapshot.Single(w => w.Id == second.Id).Instance &&
            actions.Activated.Last().IsMinimized && !menu.Visible, "Wrong minimized member or retained popup");
        Set(third.Id, first, second, third);
        WaitFor(() => tracker.Snapshot.Any(w => w.Id == third.Id && w.IsActive), "Focus transition");
        tile.PerformClick();
        Program.Check(((ToolStripMenuItem)menu.Items[2]).Checked && tile.Image == icon, "Focus replaced tile or failed to update");
        var stale = menu.Items[1];
        Set(first.Id, first, third);
        // Advance the tracker through removal and reuse without dispatching its pending UI message.
        Program.Check(SpinWait.SpinUntil(() => tracker.Snapshot.Count == 2, 3000), "Removal was not observed");
        Set(first.Id, first, third, second with { Title = "Reutilizada" });
        Program.Check(SpinWait.SpinUntil(() => tracker.Snapshot.Count == 3, 3000), "Reused HWND was not observed");
        stale.PerformClick();
        Pump(90);
        Program.Check(actions.Activated.Count == 2 && stale.IsDisposed, "Stale row acted on a reused HWND");
        menu.Close();
        dock.SelectAppBarMode(true);
        Program.Check(tile.OpenWindowCount > 1 && dock.Bounds.Contains(tile.RectangleToScreen(tile.ClientRectangle)),
            "Grouped windows moved outside the vertical dock");
        Set(first.Id, first);
        WaitFor(() => tile.OpenWindowCount == 1 && tile.IsActiveWindow, "Single active app did not return in AppBar");
        tile.PerformClick();
        WaitFor(() => actions.Minimized.Any(w => w.Instance == tracker.Snapshot.Single(x => x.Id == first.Id).Instance),
            "Active single window could not be minimized from AppBar");
        Set(0, first with { IsMinimized = true });
        WaitFor(() => tile.IsMinimizedWindow, "Minimized app did not appear in AppBar");
        int activatedBeforeRestore = actions.Activated.Count;
        tile.PerformClick();
        WaitFor(() => actions.Activated.Count > activatedBeforeRestore, "Minimized app could not be restored from AppBar");
        Set(third.Id, first, second, third);
        WaitFor(() => tile.OpenWindowCount == 3 && tile.IsActiveWindow, "AppBar group fixture was not restored");
        tile.PerformClick();
        Program.Check(dock.IsAppBarRegistered && tile.Text.Length == 0 && menu.Items.Count == 3 &&
            Screen.FromControl(tile).WorkingArea.Contains(menu.Bounds), "AppBar selector or bounds");
        Program.Check(DockSmoke.Key(menu, Keys.Escape) && !menu.Visible && dock.Visible, "Escape did not dismiss only the selector");
        dock.SelectAppBarMode(false);
        menu.Show(tile, Point.Empty);
        var context = menu.Items.OfType<ToolStripMenuItem>().First();
        Program.Check(context.DropDownItems.Count == 3 && context.DropDownItems[1].Available, "Per-window context actions");
        context.DropDownItems[1].PerformClick();
        WaitFor(() => actions.Minimized.Any(w => w.Instance == tracker.Snapshot.Single(x => x.Id == first.Id).Instance),
            "Grouped context action targeted the wrong member");
        menu.Close();
        void Pin(bool enabled) => DockSmoke.Edit(dock, true, dialog =>
            Descendants(dialog).OfType<CheckBox>().Single(c => c.Text == "Bloc de notas").Checked = enabled);
        Pin(false);
        Program.Check(divider.Visible && tile.OpenWindowCount == 3, "Unpinning open group lost section divider");
        Program.Check(WindowButtons(dock).Single() == tile && tile.OpenWindowCount == 3 &&
            Program.Center(tile.Image!) == Color.Magenta.ToArgb(), "Unpin lost the open group or its custom icon");
        Pin(true);
        Program.Check(!divider.Visible && Program.Center(tile.Image!) == Color.Magenta.ToArgb(),
            "Repinning retained empty section or replaced the custom icon");
        Program.Check(WindowButtons(dock).Length == 0 && tile.Name == launcher.Id && tile.OpenWindowCount == 3,
            "Repinning duplicated or replaced the tile");
        Set(0);
        WaitFor(() => tile.OpenWindowCount == 0, "Pin disappeared or stayed open after last close");
        tile.PerformClick();
        Program.Check(launcher.Launches == 2 && !tile.IsDisposed, "Empty pin lost its launcher");
        int overflowCount = Screen.FromControl(dock).WorkingArea.Height / menu.Font.Height + 4;
        var overflow = Enumerable.Range(0, overflowCount)
            .Select(i => Candidate(0x800 + i, $"Documento {i}", 800 + i, false)).ToArray();
        Set(0, overflow);
        WaitFor(() => tile.OpenWindowCount == overflow.Length, "Overflow fixture incomplete");
        tile.PerformClick();
        for (int i = 1; i < overflow.Length; i++) DockSmoke.Key(menu, Keys.Down);
        var last = menu.Items[overflow.Length - 1];
        Program.Check(last.Selected && menu.DisplayRectangle.IntersectsWith(last.Bounds) &&
            Screen.FromControl(dock).WorkingArea.Contains(menu.Bounds), "Last row unreachable on constrained display");
        DockSmoke.Key(menu, Keys.Enter);
        WaitFor(() => actions.Activated.Last().Id == overflow[^1].Id, "Offscreen member could not be activated");
        tile.PerformClick();
        var closingRow = menu.Items[0];
        dock.Close();
        Program.Check(closingRow.IsDisposed && menu.IsDisposed && tile.IsDisposed && !tracker.IsRunning && shell.RemoveCount == 1,
            "Group menu, control, tracker or AppBar survived close");
    }
}
