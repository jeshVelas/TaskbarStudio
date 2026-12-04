using FloatingDock;
using Personalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using WindowTracking;

namespace Phase1.Tests;

internal static partial class WindowIntegrationSmoke
{
    internal sealed class DesktopUnavailable(string message) : Exception(message);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    internal static void GroupAccessibility(string dir)
    {
        if (!Environment.UserInteractive) throw new DesktopUnavailable("An interactive desktop is required.");
        var launcher = new TestLauncher();
        var platform = new FakePlatform();
        var source = new FakeSource();
        var actions = new FakeActions();
        using var tracker = new WindowTracker(new WindowEnumerator(platform, []), source);
        using var dock = new DockForm(false, new ThemeCatalog(dir), new ProfileStore(dir), [launcher],
            tracker, actions, new DockPositionModeTests.FakeAppBarPlatform());
        dock.Show();
        WaitFor(() => source.Started.IsSet, "Tracker did not start");
        var tile = Descendants(dock).OfType<BarButton>().Single(b => b.Name == launcher.Id);
        if (DockSmoke.GetForegroundWindow() != dock.Handle)
        {
            bool accepted = SetForegroundWindow(dock.Handle);
            var wait = Stopwatch.StartNew();
            while (DockSmoke.GetForegroundWindow() != dock.Handle && wait.Elapsed < TimeSpan.FromSeconds(3))
                Pump(10);
            RequireForeground($"initial activation, SetForegroundWindow={accepted}");
        }
        Program.Check(tile.Focus() && tile.Focused, $"Could not focus {tile.Name} on the active dock");
        var accessible = tile.AccessibilityObject;
        void RequireForeground(string step)
        {
            if (DockSmoke.GetForegroundWindow() != dock.Handle)
                throw new DesktopUnavailable($"{step}: dock outside foreground, active={Form.ActiveForm == dock}, " +
                    $"control={tile.Name}, threadFocus={tile.Focused}, MSAA={tile.AccessibilityObject.State}");
        }
        int L(int n) => tile.LogicalToDeviceUnits(n);
        double PixelContrast(int x, int y)
        {
            using var picture = new Bitmap(tile.Width, tile.Height);
            tile.DrawToBitmap(picture, tile.ClientRectangle);
            return Contrast(picture.GetPixel(x, y), tile.BackColor);
        }
        int dotSize = Math.Max(2, L(3));
        int dotX = L(5) + dotSize / 2;
        int DotY() => tile.Height - L(3) - dotSize + dotSize / 2;
        double MinimizedMark(int inset) => PixelContrast(tile.Width - L(inset), tile.Height - L(5));
        var issues = new List<string>();
        void Check(bool condition, string message) { if (!condition) issues.Add(message); }
        Check(accessible.Name == launcher.Label && accessible.Role == AccessibleRole.PushButton &&
            accessible.DefaultAction == "Abrir aplicación" && accessible.Description!.Contains("fijado"),
            "Empty pin lacks name, type or launch action in the accessibility API");
        Check(PixelContrast(dotX, DotY()) < 3, "Empty pin painted an open-window dot");
        DockSmoke.Key(tile, Keys.Space, dispatch: true);
        Check(launcher.Launches == 1, "Space did not launch exactly once");
        var first = Candidate(0x731, "Primera", 731, false);
        var second = Candidate(0x732, "Segunda", 732, true);
        var third = Candidate(0x733, "", 733, false) with { HasAppWindowStyle = true };
        var temporary = Candidate(0x734, "Temporal", 734, false) with { Application = null };
        void Set(nint active, params WindowCandidate[] windows)
        {
            long revision = dock.ApplicationGroups.Revision;
            platform.Set(windows, active);
            source.RequestReconcile();
            WaitFor(() => dock.ApplicationGroups.Revision > revision, "Group revision did not advance");
        }
        Set(second.Id, second, temporary);
        var other = WindowButtons(dock).Single();
        Check(other.AccessibilityObject.Description!.Contains("temporal") &&
            accessible.DefaultAction == "Restaurar ventana", "Temporary type or single minimized action missing");
        string FocusedControl() => Descendants(dock).FirstOrDefault(c => c.Focused)?.AccessibleName ?? "(fuera del dock)";
        RequireForeground("group update");
        Program.Check(tile.Focused, $"Group update moved focus to {FocusedControl()}");
        void CheckNavigation(string theme, bool vertical)
        {
            string context = $"{theme}, AppBar={vertical}";
            RequireForeground(context);
            Program.Check(dock.IsAppBarRegistered == vertical, context);
            bool forward = DockSmoke.Key(tile, Keys.Tab);
            var otherState = other.AccessibilityObject.State;
            var pinAway = accessible.State;
            RequireForeground(context);
            Program.Check(forward && other.Focused && otherState.HasFlag(AccessibleStates.Focused) &&
                !pinAway.HasFlag(AccessibleStates.Focused), $"Tab reached {FocusedControl()}, {context}");
            bool backward = DockSmoke.Key(other, Keys.Shift | Keys.Tab);
            var pinState = accessible.State;
            RequireForeground(context);
            Program.Check(backward && tile.Focused && pinState.HasFlag(AccessibleStates.Focused),
                $"Shift+Tab reached {FocusedControl()}, MSAA={pinState}, {context}");
            DockSmoke.CheckFocusFrame(tile);
            Console.WriteLine($"Foreground verified, pin={tile.Name}, MSAA={pinState}, {context}");
        }
        void CheckBothModes(string theme)
        {
            CheckNavigation(theme, false);
            dock.SelectAppBarMode(true);
            CheckNavigation(theme, true);
            dock.SelectAppBarMode(false);
        }
        CheckBothModes("minimal-dark");
        Check(PixelContrast(dotX, DotY()) >= 3 && PixelContrast(dotX + dotSize + 2, DotY()) < 3,
            "Single window did not paint exactly one open-window dot");
        double dark = MinimizedMark(12);
        DockSmoke.Edit(dock, true, dialog =>
        {
            var themes = Descendants(dialog).OfType<ComboBox>().Single(c => c.AccessibleName == "Tema activo");
            themes.SelectedItem = themes.Items.Cast<Theme>().Single(t => t.Id == "minimal-light");
        });
        double light = MinimizedMark(12);
        RequireForeground("after theme dialog");
        Program.Check(tile.Focus(), "Could not focus the pin after changing theme");
        CheckBothModes("minimal-light");
        Console.WriteLine($"Minimized marker/surface contrast, dark={dark:F2}, light={light:F2}");
        Check(dark >= 3 && light >= 3, "Minimized marker contrast below 3:1");

        Set(first.Id, first, second, third, temporary);
        Check(accessible.Name!.Contains("3 ventanas") && accessible.DefaultAction == "Elegir ventana" &&
            accessible.Description!.Contains("1 minimizada") && accessible.Description.Contains("activa"),
            "Group accessibility does not describe count, action or mixed state");
        Check(PixelContrast(dotX + dotSize + 2, DotY()) >= 3 &&
            PixelContrast(tile.Width - L(8), L(8)) >= 3 && MinimizedMark(9) >= 3 && MinimizedMark(12) < 3,
            "Multiple, active or interrupted minimized marker missing");
        // Remove the focused row while two siblings remain, keeping the menu open.
        tile.Focus();
        DockSmoke.Key(tile, Keys.Space, dispatch: true);
        var menu = tile.ContextMenuStrip!;
        Check(menu.Visible, "Space did not open picker");
        if (!menu.Visible) tile.PerformClick();
        var focusedRow = menu.Items.Cast<ToolStripItem>().Single(r => r.AccessibleName!.Contains("Segunda"));
        Check(focusedRow.AccessibilityObject.Name!.Contains("Segunda · minimizada") &&
            focusedRow.AccessibilityObject.Role == AccessibleRole.MenuItem, "Missing accessible selector row");
        bool released = false;
        focusedRow.Disposed += (_, _) => released = true;
        focusedRow.Select();
        int selectedIndex = menu.Items.IndexOf(focusedRow);
        var next = menu.Items[Math.Min(selectedIndex + 1, menu.Items.Count - 1)];
        if (next == focusedRow) next = menu.Items[selectedIndex - 1];
        Set(first.Id, first, third, temporary);
        Check(released && !menu.Items.Contains(focusedRow) && menu.Visible && next.Selected,
            "Removing the selected member did not release its row and select the nearest sibling");
        Check(DockSmoke.Key(menu, Keys.Escape) && !menu.Visible && tile.Focused && dock.Visible,
            "Escape lost the originating group focus");
        DockSmoke.Key(tile, Keys.Shift | Keys.F10, dispatch: true);
        Check(menu.Visible && menu.Items.OfType<ToolStripMenuItem>().All(r => r.HasDropDownItems),
            "Shift+F10 did not open the contextual actions");
        menu.Close();
        tile.PerformClick();
        dock.SelectAppBarMode(true);
        Check(dock.IsAppBarRegistered && !menu.Visible && menu.Items.Count == 0, "Floating picker survived AppBar transition");
        menu.Close();
        tile.PerformClick();
        Check(Screen.FromControl(tile).WorkingArea.Contains(menu.Bounds) &&
            tile.AccessibilityObject.Name!.Contains("2 ventanas"), "Vertical picker bounds or icon-only name");
        dock.SelectAppBarMode(false);
        Check(!menu.Visible && menu.Items.Count == 0, "AppBar picker survived floating transition");
        tile.PerformClick();
        var mouseRow = menu.Items.Cast<ToolStripItem>().Single(r => r.AccessibleName!.Contains("Ventana sin título"));
        DockSmoke.ClickMenuRow(menu, mouseRow);
        WaitFor(() => actions.Activated.TryPeek(out var target) && target.Instance == tracker.Snapshot.Single(w => w.Id == third.Id).Instance,
            "Mouse selection did not activate the chosen instance");
        Check(!menu.Visible, "Mouse selection left the selector open");
        dock.Close();
        Program.Check(issues.Count == 0, string.Join(" | ", issues));
    }

    private static double Contrast(Color first, Color second)
    {
        static double Channel(byte value)
        {
            double s = value / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }
}
