using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", ExactSpelling = true)]
    private static extern nint BatteryWindowStyle(nint window, int index);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint RealChildWindowFromPoint(nint parent, Point point);

    internal static void BatteryDesktopStates()
    {
        foreach (byte source in new byte[] { 0, 1, 255 })
        foreach (byte level in new byte[] { 0, 50, 100, 255 })
        {
            var absent = BatteryState.Decode(source, 128, level);
            Check(absent is { Presence: BatteryPresence.Absent, Percent: null, Charging: null, Low: false } &&
                absent.Status == "Sin batería" && !absent.Description.Contains('%'),
                "No-system-battery flag must suppress all apparent battery percentages");
        }
        var fake = new TestPower();
        using var monitor = new PowerMonitor(fake);
        monitor.Start(1);
        Check(monitor.State.Supply == PowerSupply.Electrical && !monitor.ShowIndicator,
            "AC connected without battery was mistaken for a battery");
        fake.Current = BatteryState.Decode(1, 255, 255);
        monitor.Refresh();
        Check(monitor.State.Presence == BatteryPresence.Unknown && !monitor.ShowIndicator,
            "AC with unknown presence must not invent a battery");
        fake.FailRead = true;
        monitor.Refresh();
        Check(monitor.State.Error != null && monitor.State.Presence == BatteryPresence.Unknown && !monitor.ShowIndicator,
            "Read error must remain distinct from confirmed absence");
        fake.FailRead = false;
        // A UPS exposed by Windows as a system battery uses this same aggregate status.
        // There is no reliable laptop/desktop/UPS discriminator in SYSTEM_POWER_STATUS.
        fake.Current = BatteryState.Decode(1, 1, 100);
        monitor.Refresh();
        Check(monitor.ShowIndicator && monitor.State.Flow == BatteryFlow.Connected && monitor.State.Percent == 100,
            "An AC-powered system battery/UPS-like report must not be suppressed as a desktop");
        fake.Current = BatteryState.Decode(255, 255, 255);
        monitor.Refresh();
        Check(monitor.ShowIndicator && monitor.State.Percent == null && monitor.State.Charging == null,
            "Previously confirmed presence must remain explicit but percentage unknown");
    }

    private static BarButton DesktopBatteryButton(DockForm dock) =>
        Descendants(dock).OfType<BarButton>().Single(button => button.Name == "battery");

    private static void CheckDesktopHidden(DockForm dock, bool vertical)
    {
        var battery = DesktopBatteryButton(dock);
        Check(!battery.Visible && !battery.TabStop && !battery.CanSelect && !battery.CanFocus,
            "Desktop battery must not be visible, focusable or a Tab stop");
        Check(!battery.Focus(), "Hidden battery accepted focus");
        Check((BatteryWindowStyle(battery.Handle, -16).ToInt64() & 0x10000000) == 0,
            "Hidden battery still has native WS_VISIBLE");
        Check((battery.AccessibilityObject.State & (AccessibleStates.Invisible | AccessibleStates.Offscreen)) != 0,
            "Hidden battery is exposed as an onscreen accessible control");
        Check(dock.DisplayedBattery.Percent == null && battery.Text.Length == 0 && battery.Image == null &&
            !battery.AccessibleDescription!.Contains('%'), "Hidden battery retained previous percentage/text/artwork");
        var tips = (ToolTip)typeof(DockForm).GetField("toolTips", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dock)!;
        Check(!(tips.GetToolTip(battery) ?? "").Contains('%'), "Hidden battery tooltip retained a percentage");
        battery.PerformClick();
        battery.AccessibilityObject.DoDefaultAction();
        SendMessageW(battery.Handle, 0x00F5, 0, 0); // BM_CLICK to our hidden test control only.
        Application.DoEvents();
        Check(!dock.OwnedForms.OfType<BatteryPanel>().Any(), "A hidden battery action opened its panel");

        var system = Descendants(dock).Single(control => control.Name == "system-zone");
        var visible = system.Controls.OfType<BarButton>().Where(button => button.Visible).ToArray();
        Check(visible.Select(button => button.Name).SequenceEqual(new[] { "connections", "audio", "system-settings", "local-clock" }),
            "Desktop system controls are missing, reordered or include an invisible battery slot");
        foreach (var button in visible)
        {
            var center = system.PointToClient(button.PointToScreen(new Point(button.Width / 2, button.Height / 2)));
            Check(RealChildWindowFromPoint(system.Handle, center) == button.Handle,
                $"Hidden battery intercepts native local input for {button.Name}");
            var bounds = button.RectangleToScreen(button.ClientRectangle);
            Check(system.RectangleToScreen(system.ClientRectangle).Contains(bounds) &&
                visible.All(other => other == button || !bounds.IntersectsWith(other.RectangleToScreen(other.ClientRectangle))),
                $"Desktop control {button.Name} is clipped or overlaps another control");
        }
        for (int i = 1; i < visible.Length; i++)
            Check(vertical ? visible[i].Top == visible[0].Top + i * (visible[0].Height + visible[0].Margin.Vertical) +
                    (i >= 2 ? system.Controls.Cast<Control>().Single(c => c.Name == "system-divider").Height +
                        system.Controls.Cast<Control>().Single(c => c.Name == "system-divider").Margin.Vertical : 0)
                : visible[i].Top == visible[0].Top, "System controls lost compact alignment");
        CheckCapsuleRegion(dock, vertical);
    }

    private static string DesktopGeometry(DockForm dock)
    {
        string Children(Control parent) => string.Join(";", parent.Controls.Cast<Control>().Where(c => c.Visible)
            .Select(c => $"{c.Name}:{c.Bounds}:{c.Margin}"));
        var system = Descendants(dock).Single(c => c.Name == "system-zone");
        return $"{dock.Bounds}|{system.Bounds}|{Children(system)}";
    }

    private static void CheckNoReservedBatterySpace(DockForm dock)
    {
        var battery = DesktopBatteryButton(dock);
        var system = battery.Parent!;
        int index = system.Controls.GetChildIndex(battery);
        string before = DesktopGeometry(dock);
        nint regionBefore = CreateRectRgn(0, 0, 0, 0), regionAfter = CreateRectRgn(0, 0, 0, 0);
        try
        {
            Check(GetWindowRgn(dock.Handle, regionBefore) != 0, "Missing desktop native region");
            system.Controls.Remove(battery);
            typeof(DockForm).GetMethod("FitToArea", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(dock, [Screen.FromControl(dock).WorkingArea]);
            Check(DesktopGeometry(dock) == before, "Hidden battery reserves space compared with physically removing the test control");
            Check(GetWindowRgn(dock.Handle, regionAfter) != 0 && EqualRgn(regionBefore, regionAfter),
                "Hidden battery reserves an invisible part of the native window region");
        }
        finally
        {
            system.Controls.Add(battery);
            system.Controls.SetChildIndex(battery, index);
            DeleteObject(regionBefore);
            DeleteObject(regionAfter);
        }
    }

    private static void DesktopMatrix(DockForm dock, Action<bool> check)
    {
        foreach (string theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(dock, theme, true);
            foreach (bool vertical in new[] { false, true })
            {
                dock.SelectAppBarMode(vertical);
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    SetTestDpi(dock, dpi);
                    if (vertical) { dock.SelectAppBarMode(false); dock.SelectAppBarMode(true); }
                    Application.DoEvents();
                    check(vertical);
                }
                Console.WriteLine($"  Desktop {theme}, {(vertical ? "AppBar simulated" : "floating")}, 96/120/144/192 DPI: PASS");
            }
        }
    }

    internal static void BatteryDesktopLayout(string dir)
    {
        string desktop = DesktopProbe.Snapshot();
        var fake = new TestPower();
        using var dock = BatteryDock(dir, fake);
        dock.Show(); Application.DoEvents();
        DesktopMatrix(dock, vertical =>
        {
            Check(dock.DisplayedBattery.Presence == BatteryPresence.Absent && dock.DisplayedBattery.Supply == PowerSupply.Electrical,
                "Desktop fixture must be AC-powered with confirmed absent battery");
            CheckDesktopHidden(dock, vertical);
            CheckNoReservedBatterySpace(dock);
            CheckDesktopHidden(dock, vertical);
        });
        dock.Close();
        Check(fake.Registrations == fake.Releases && DesktopProbe.Snapshot() == desktop,
            "Desktop fixture leaked registrations or changed real Shell work area");
    }

    internal static void BatteryDesktopTransitions(string dir)
    {
        var fake = new TestPower { Current = BatteryState.Decode(0, 0, 50) };
        using var dock = BatteryDock(dir, fake);
        dock.Show(); Application.DoEvents();
        var battery = DesktopBatteryButton(dock);
        void Publish(BatteryState state)
        {
            fake.FailRead = false;
            fake.Current = state;
            PowerBroadcast(dock); Application.DoEvents();
        }
        DesktopMatrix(dock, vertical =>
        {
            Publish(BatteryState.Decode(0, 0, 50));
            Check(battery.Visible && dock.DisplayedBattery.Percent == 50, "Laptop fixture must start with a valid battery");
            battery.PerformClick(); Application.DoEvents();
            Check(dock.OwnedForms.OfType<BatteryPanel>().Any(), "Present-battery panel did not open");
            Publish(BatteryState.Decode(1, 128, 50));
            CheckDesktopHidden(dock, vertical);
            string absentGeometry = DesktopGeometry(dock);
            Publish(BatteryState.Decode(1, 255, 255));
            Check(dock.DisplayedBattery.Presence == BatteryPresence.Unknown, "Unknown must not become absent");
            CheckDesktopHidden(dock, vertical);
            Check(DesktopGeometry(dock) == absentGeometry, "Unknown after absent changed the desktop geometry");
            fake.FailRead = true;
            PowerBroadcast(dock); Application.DoEvents();
            Check(dock.DisplayedBattery.Error != null && dock.DisplayedBattery.Percent == null, "Temporary error retained an old value");
            CheckDesktopHidden(dock, vertical);
            Check(DesktopGeometry(dock) == absentGeometry, "Error after absent added a battery slot");
            Publish(BatteryState.Decode(1, 128, 255));
            Check(dock.DisplayedBattery.Error == null && DesktopGeometry(dock) == absentGeometry, "Absent recovery retained stale error/layout");
            Publish(BatteryState.Decode(1, 8, 50));
            battery.PerformClick(); Application.DoEvents();
            var panel = dock.OwnedForms.OfType<BatteryPanel>().Single();
            fake.FailRead = true;
            PowerBroadcast(dock); Application.DoEvents();
            Check(battery.Visible && dock.DisplayedBattery.Percent == null && !battery.AccessibleDescription!.Contains("50") &&
                !Descendants(panel).OfType<Label>().Any(label => label.Text == "50 %"), "Known laptop read error retained a percentage");
            Publish(BatteryState.Decode(255, 255, 255));
            Check(battery.Visible && dock.DisplayedBattery.Presence == BatteryPresence.Unknown && dock.DisplayedBattery.Error == null,
                "Unknown after confirmed presence must retain only an unknown indicator");
            Publish(BatteryState.Decode(0, 2, 10));
            Check(battery.Visible && dock.DisplayedBattery.Percent == 10 && dock.DisplayedBattery.Flow == BatteryFlow.Discharging,
                "Laptop recovery did not display fresh low-battery state");
            Publish(BatteryState.Decode(1, 128, 255));
            CheckDesktopHidden(dock, vertical);
            int reads = fake.Reads;
            PowerBroadcast(dock, 4);
            fake.Current = BatteryState.Decode(1, 1, 100);
            PowerBroadcast(dock); Application.DoEvents();
            Check(fake.Reads == reads && !battery.Visible, "Simulated suspend changed desktop state");
            PowerBroadcast(dock, 18); PowerBroadcast(dock, 7); Application.DoEvents();
            Check(fake.Reads == reads + 1 && battery.Visible && dock.DisplayedBattery.Percent == 100,
                "Simulated resume failed to discover battery/UPS-like presence");
            Publish(BatteryState.Decode(1, 128, 255));
            CheckDesktopHidden(dock, vertical);
            Check(DesktopGeometry(dock) == absentGeometry, "Present/absent/resume cycle did not restore exact desktop geometry");
        });
        dock.SelectAppBarMode(false);
        SetTestDpi(dock, (int)DesktopProbe.GetDpiForWindow(dock.Handle));
        void Cycle(int i) => Publish(i % 2 == 0 ? BatteryState.Decode(0, 0, 50) : BatteryState.Decode(1, 128, 255));
        for (int i = 0; i < 20; i++) Cycle(i);
        using var process = Process.GetCurrentProcess();
        uint gdiBefore = DesktopProbe.GetGuiResources(process.Handle, 0), userBefore = DesktopProbe.GetGuiResources(process.Handle, 1);
        for (int i = 0; i < 400; i++) Cycle(i);
        uint gdiAfter = DesktopProbe.GetGuiResources(process.Handle, 0), userAfter = DesktopProbe.GetGuiResources(process.Handle, 1);
        Check(gdiAfter <= gdiBefore + 2 && userAfter <= userBefore + 2,
            $"Desktop transitions leaked GDI/USER: {gdiBefore}/{userBefore} -> {gdiAfter}/{userAfter}");
        Console.WriteLine($"  400 present/absent updates: GDI {gdiBefore}->{gdiAfter}, USER {userBefore}->{userAfter}");
        CheckDesktopHidden(dock, false);
        dock.Close();
        Check(fake.Registrations == fake.Releases, "Desktop transitions leaked power registrations");
    }

    internal static void BatteryDesktopKeyboard(string dir)
    {
        var fake = new TestPower();
        using var dock = BatteryDock(dir, fake);
        dock.Show(); dock.Activate(); Application.DoEvents();
        if (GetForegroundWindow() != dock.Handle)
            throw new WindowIntegrationSmoke.DesktopUnavailable("Desktop Tab traversal needs an interactively active dock; activation was not forced.");
        var battery = DesktopBatteryButton(dock);
        var audio = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "audio");
        var settings = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "system-settings");
        audio.Focus();
        Check(Key(audio, Keys.Tab) && settings.Focused && Key(settings, Keys.Shift | Keys.Tab) && audio.Focused && !battery.Focused,
            "Hidden battery intercepted Tab/Shift+Tab between Audio and Settings");
        fake.Current = BatteryState.Decode(1, 8, 50);
        PowerBroadcast(dock); Application.DoEvents();
        audio.Focus();
        Check(Key(audio, Keys.Tab) && battery.Focused, "Present laptop battery lost its Tab position");
        Key(battery, Keys.Space, true); Application.DoEvents();
        var panel = dock.OwnedForms.OfType<BatteryPanel>().Single();
        Check(Key(panel, Keys.Escape) && battery.Focused, "Laptop battery keyboard panel/Escape regressed");
    }
}
