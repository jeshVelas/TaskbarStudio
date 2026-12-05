using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using FloatingDock;
using Personalization;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    [DllImport("user32.dll")] private static extern bool GetKeyboardState([Out] byte[] state);
    [DllImport("user32.dll")] private static extern bool SetKeyboardState(byte[] state);
    [DllImport("user32.dll")] private static extern nint SendMessageW(nint hwnd, int message, nint wParam, nint lParam);

    // Dispatch to this test menu only. The desktop pointer stays in place.
    internal static void ClickMenuRow(ContextMenuStrip menu, ToolStripItem row)
    {
        var bounds = row.Bounds;
        int point = ((bounds.Top + bounds.Height / 2) << 16) | (bounds.Left + bounds.Width / 2);
        SendMessageW(menu.Handle, 0x0201, 1, point);
        SendMessageW(menu.Handle, 0x0202, 0, point);
    }

    // Feed the WinForms keyboard pipeline. Modifier state is local to this test's input thread.
    internal static bool Key(Control target, Keys chord, bool dispatch = false)
    {
        var original = new byte[256];
        Program.Check(GetKeyboardState(original), "Cannot read keyboard state");
        var state = (byte[])original.Clone();
        state[(int)Keys.ControlKey] = chord.HasFlag(Keys.Control) ? (byte)128 : (byte)0;
        state[(int)Keys.ShiftKey] = chord.HasFlag(Keys.Shift) ? (byte)128 : (byte)0;
        state[(int)Keys.Menu] = chord.HasFlag(Keys.Alt) ? (byte)128 : (byte)0;
        try
        {
            Program.Check(SetKeyboardState(state), "Cannot set thread keyboard state");
            var msg = Message.Create(target.Handle, chord.HasFlag(Keys.Alt) ? 0x104 : 0x100, (int)(chord & Keys.KeyCode), 0);
            bool handled = target.PreProcessMessage(ref msg);
            if (dispatch)
            {
                if (!handled) SendMessageW(target.Handle, msg.Msg, msg.WParam, msg.LParam);
                SendMessageW(target.Handle, msg.Msg + 1, msg.WParam, unchecked((int)0xC0000001));
            }
            return handled;
        }
        finally { SetKeyboardState(original); }
    }

    internal static void Surface(string dir)
    {
        string desktop = DesktopProbe.Snapshot();
        var profiles = new ProfileStore(dir);
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), profiles);
        dock.Show();
        Application.DoEvents();
        var area = Screen.FromControl(dock).WorkingArea;
        Program.Check(dock.FormBorderStyle == FormBorderStyle.None && !dock.TopMost &&
            area.Contains(dock.Bounds), "Frame, z-order or work-area bounds");
        int WidthFor(int count)
        {
            Edit(dock, true, dialog =>
            {
                var boxes = Descendants(dialog).OfType<CheckBox>().ToArray();
                boxes.Single(c => c.Text == "Calculadora").Checked = count >= 2;
                boxes.Single(c => c.Text == "Explorador").Checked = count >= 3;
            });
            var visible = Descendants(dock).OfType<Button>().Where(b => b.Visible).ToArray();
            Program.Check(visible.Length == count + 5 && visible.All(b => dock.Bounds.Contains(b.RectangleToScreen(b.ClientRectangle))),
                "Visible controls clipped or missing");
            var applications = Descendants(dock).Single(c => c.Name == "application-zone").Controls.OfType<BarButton>()
                .Where(b => b.Visible).ToArray();
            Program.Check(applications.Length == count && applications.All(b => b.Size == applications[0].Size &&
                b.Text.Length == 0 && !string.IsNullOrWhiteSpace(b.AccessibleName)), "Application tiles are not compact and uniform");
            var searchZone = Descendants(dock).Single(c => c.Name == "search-zone");
            var systemZone = Descendants(dock).Single(c => c.Name == "system-zone");
            Program.Check(searchZone.Controls.OfType<Button>().Any(b => b.Name == "document-search") &&
                systemZone.Controls.OfType<Button>().Any(b => b.Name == "audio") &&
                systemZone.Controls.OfType<Button>().Any(b => b.Name == "connections") &&
                systemZone.Controls.OfType<Button>().Any(b => b.Name == "local-clock"), "System controls mixed with applications");
            Program.Check(!systemZone.Controls.OfType<Button>().Any(b => b.AccessibleName == "Cerrar"),
                "Close command remains in the system zone");
            return dock.Width;
        }
        int three = WidthFor(3), two = WidthFor(2), one = WidthFor(1);
        Console.WriteLine($"DPI={dock.DeviceDpi} widths(px) 3={three}, 2={two}, 1={one}");
        Program.Check(three > two && two > one, "Width did not follow application count");
        WidthFor(3);
        var buttons = new[] { Descendants(dock).Single(c => c.Name == "search-zone").Controls.OfType<Button>().Single(),
            Descendants(dock).Single(c => c.Name == "application-zone").Controls.OfType<Button>().First(),
            Descendants(dock).Single(c => c.Name == "system-zone").Controls.OfType<Button>().First() };
        dock.Activate();
        buttons[0].Focus();
        Program.Check(Key(buttons[0], Keys.Tab) && buttons[1].Focused, "Tab order");
        Program.Check(Key(buttons[1], Keys.Shift | Keys.Tab) && buttons[0].Focused, "Reverse tab order");
        dock.BeginInvoke(() =>
        {
            var settings = dock.OwnedForms.OfType<ThemeSettings>().Single();
            Program.Check(Key(settings.ActiveControl!, Keys.Escape), "Escape did not cancel settings");
        });
        Program.Check(Key(buttons[0], Keys.Control | Keys.Oemcomma) && dock.Visible, "Ctrl+, routing");
        var start = dock.Location;
        Program.Check(Key(buttons[0], Keys.Alt | Keys.Up) && dock.Top < start.Y, "Keyboard movement");
        var grip = Descendants(dock).Single(c => c.AccessibleName == "Mover barra");
        var before = dock.Location;
        SendMessageW(grip.Handle, 0x201, 1, (5 << 16) | 5); // WM_LBUTTONDOWN
        SendMessageW(grip.Handle, 0x200, 1, (5 << 16) | 45); // WM_MOUSEMOVE
        SendMessageW(grip.Handle, 0x202, 0, (5 << 16) | 5);
        Program.Check(dock.Left == before.X + 40 && !grip.Capture && area.Contains(dock.Bounds), "Grip drag");
        var moved = dock.Location;
        WidthFor(2);
        Program.Check(dock.Location == moved, "Apply reset manual placement");
        dock.ContextMenuStrip!.Items[1].PerformClick();
        Program.Check(dock.Location == DockPlacement.BottomCenter(area, dock.Size, dock.LogicalToDeviceUnits(10)), "Recenter");
        Program.Check(DesktopProbe.Snapshot() == desktop, "Bar changed Windows taskbar or work area");
        Program.Check(Key(buttons[0], Keys.Escape) && !dock.Visible, "Escape did not close bar");
        using var reopened = CreateIsolatedDock(false, new ThemeCatalog(dir), profiles);
        reopened.Show();
        reopened.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "Cerrar").PerformClick();
        Program.Check(!reopened.Visible, "Context menu did not close bar");
        Program.Check(DesktopProbe.Snapshot() == desktop, "Desktop changed on close");
    }

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, nint parameter);
    private delegate bool EnumWindow(nint window, nint parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out int processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder name, int capacity);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint parent, EnumWindow callback, nint parameter);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, int size);
    [DllImport("kernel32.dll")] private static extern Microsoft.Win32.SafeHandles.SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetPackageFamilyName(Microsoft.Win32.SafeHandles.SafeProcessHandle process, ref uint length, StringBuilder name);

    private static bool IsCalculatorProcess(nint window)
    {
        GetWindowThreadProcessId(window, out int pid);
        using var handle = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        var family = new StringBuilder(128);
        uint length = (uint)family.Capacity;
        return !handle.IsInvalid && GetPackageFamilyName(handle, ref length, family) == 0 &&
            family.ToString().Equals("Microsoft.WindowsCalculator_8wekyb3d8bbwe", StringComparison.OrdinalIgnoreCase);
    }

    private static List<nint> ApplicationWindows(string id)
    {
        var found = new List<nint>();
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) != 0 || cloaked != 0)
                return true;
            var cls = new StringBuilder(128);
            GetClassName(hwnd, cls, cls.Capacity);
            var name = cls.ToString();
            if (id == "explorer" && name == "CabinetWClass" || id == "notepad" && name == "Notepad")
                found.Add(hwnd);
            else if (id == "calculator" && name is "WinUIDesktopWin32WindowClass" or "ApplicationFrameWindow" or "Windows.UI.Core.CoreWindow")
            {
                bool matches = IsCalculatorProcess(hwnd);
                if (!matches && name == "ApplicationFrameWindow")
                {
                    EnumChildWindows(hwnd, (child, _) =>
                    {
                        matches = IsCalculatorProcess(child);
                        return !matches;
                    }, 0);
                }
                if (matches) found.Add(hwnd);
            }
            return true;
        }, 0);
        return found;
    }

    // Opt-in observation. Windows can reuse a user's existing application or host.
    internal static void RealLaunch(string dir)
    {
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir));
        dock.Show();
        var missing = new List<string>();
        foreach (var item in LauncherItem.BuiltIns)
        {
            var button = Descendants(dock).OfType<Button>().Single(b => b.Name == item.Id);
            dock.Activate();
            button.Focus();
            var before = ApplicationWindows(item.Id).ToHashSet();
            nint previousForeground = GetForegroundWindow();
            if (!Key(button, Keys.Enter)) { missing.Add(item.Label + " (Enter)"); continue; }
            var timer = Stopwatch.StartNew();
            nint opened = 0;
            while (opened == 0 && timer.Elapsed < TimeSpan.FromSeconds(10))
            {
                Application.DoEvents();
                var windows = ApplicationWindows(item.Id);
                var foreground = GetForegroundWindow();
                opened = windows.FirstOrDefault(w => !before.Contains(w) || (w == foreground && w != previousForeground));
                if (opened == 0) Thread.Sleep(100);
            }
            if (opened == 0) { missing.Add(item.Label); continue; }
            var windowClass = new StringBuilder(128);
            GetClassName(opened, windowClass, windowClass.Capacity);
            GetWindowThreadProcessId(opened, out int pid);
            Console.WriteLine($"PASS {item.Label} HWND=0x{opened:X} PID={pid} class={windowClass} " +
                $"existing={before.Contains(opened)} observed_ms={timer.ElapsedMilliseconds}");
        }
        dock.Close();
        Program.Check(missing.Count == 0, "Launch presentation unconfirmed: " + string.Join(", ", missing));
    }
}
