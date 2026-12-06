using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private sealed class TestPower : IPowerPlatform
    {
        internal BatteryState Current = BatteryState.Decode(1, 128, 255);
        internal bool FailRead, FailSubscribe;
        internal int Reads, Registrations, Releases;
        public BatteryState Read()
        {
            Reads++;
            if (FailRead) throw new Win32Exception(31);
            return Current;
        }
        public IDisposable? Subscribe(nint window, Guid setting)
        {
            if (FailSubscribe) return null;
            Registrations++;
            return new PowerLease(() => Releases++);
        }
        private sealed class PowerLease(Action release) : IDisposable
        {
            private bool disposed;
            public void Dispose() { if (!disposed) { disposed = true; release(); } }
        }
    }

    internal static void BatteryValues()
    {
        Check(Marshal.SizeOf<Win32PowerPlatform.NativeStatus>() == 12, "SYSTEM_POWER_STATUS ABI must be 12 bytes");
        Check(Marshal.OffsetOf<Win32PowerPlatform.NativeStatus>("BatteryLifeTime").ToInt32() == 4 &&
            Marshal.OffsetOf<Win32PowerPlatform.NativeStatus>("BatteryFullLifeTime").ToInt32() == 8, "Native DWORD alignment");
        foreach (int value in new[] { 0, 3, 10, 50, 100 })
        {
            var state = BatteryState.Decode(0, value < 5 ? (byte)4 : value < 33 ? (byte)2 : (byte)0, (byte)value);
            Check(state.Presence == BatteryPresence.Present && state.Percent == value &&
                state.Flow == BatteryFlow.Discharging && state.Low == (value < 33), "Real discharge/low values");
        }
        Check(BatteryState.Decode(1, 8, 50).Flow == BatteryFlow.Charging, "Charge flag");
        Check(BatteryState.Decode(1, 1, 100).Flow == BatteryFlow.Connected, "100% must not imply still charging");
        Check(BatteryState.Decode(1, 128, 100) is { Presence: BatteryPresence.Absent, Percent: null, Charging: null },
            "Absent battery must suppress conflicting level and charging values");
        Check(BatteryState.Decode(255, 255, 255) is { Presence: BatteryPresence.Unknown, Percent: null, Charging: null, Low: false },
            "255 must not be interpreted as low, charging or absent flag bits");
        Check(BatteryState.Decode(1, 0, 101).Percent == null && BatteryState.Decode(1, 0, 254).Percent == null,
            "Out-of-range percentages must stay unknown");
        Check(BatteryState.Decode(2, 0, 50).Flow == BatteryFlow.Unknown &&
            BatteryState.Decode(0, 8, 50).Flow == BatteryFlow.Unknown &&
            BatteryState.Decode(1, 64, 50).Presence == BatteryPresence.Unknown, "Contradictory/unsupported flags");
    }

    internal static void BatteryMonitor()
    {
        long time = 0;
        var fake = new TestPower();
        using var monitor = new PowerMonitor(fake, () => time);
        int updates = 0;
        monitor.Changed += () => updates++;
        monitor.Start(1);
        Check(!monitor.ShowIndicator && fake.Reads == 1 && fake.Registrations == 2, "No-battery initial state");
        monitor.Start(1);
        Check(fake.Reads == 1 && fake.Registrations == 2, "Repeated start duplicated subscriptions/read");
        foreach (var state in new[] { BatteryState.Decode(0, 1, 100), BatteryState.Decode(0, 0, 50),
            BatteryState.Decode(0, 2, 10), BatteryState.Decode(1, 8, 50), BatteryState.Decode(1, 1, 100) })
        {
            fake.Current = state;
            monitor.Refresh();
            Check(monitor.State == state && monitor.ShowIndicator, "Battery transition not published");
            int previous = updates;
            monitor.Refresh();
            Check(updates == previous, "Identical state unnecessarily repainted");
        }
        fake.FailRead = true;
        monitor.Refresh();
        Check(monitor.ShowIndicator && monitor.State is { Percent: null, Charging: null, Supply: PowerSupply.Unknown, Error: not null },
            "Read error retained stale percentage or hid a previously known battery");
        fake.FailRead = false;
        fake.Current = BatteryState.Decode(255, 255, 255);
        monitor.Refresh();
        Check(monitor.ShowIndicator && monitor.State.Presence == BatteryPresence.Unknown, "Unknown presence must stay explicit");
        int before = fake.Reads;
        time = PowerMonitor.ReconcileMilliseconds - 1;
        monitor.Reconcile();
        Check(fake.Reads == before, "Reconciliation is too frequent");
        time++;
        using var clock = new MinuteClock(new LocalClock(() => new DateTime(2026, 1, 1, 12, 0, 0), () => "es-GT"));
        int clockChanges = 0;
        clock.Changed += () => clockChanges++;
        clock.Synchronized += monitor.Reconcile;
        clock.Synchronize(); // No face change, but reconciliation must still run.
        monitor.Reconcile();
        Check(fake.Reads == before + 1 && clockChanges == 0, "Shared clock reconciliation or duplicate suppression");
        monitor.Signal(4, 0);
        time += PowerMonitor.ReconcileMilliseconds;
        monitor.Reconcile();
        monitor.Refresh();
        Check(fake.Reads == before + 1 && !monitor.Signal(10, 0), "Reads continued while suspended");
        Check(monitor.Signal(18, 0) && !monitor.Suspended, "Automatic resume");
        fake.Current = BatteryState.Decode(0, 0, 50);
        monitor.Refresh();
        Check(monitor.State.Percent == 50, "Resume did not recover a fresh sample");
        WithPowerSetting(PowerMonitor.PercentageSetting, 4, data => Check(monitor.Signal(0x8013, data), "Percentage notification"));
        WithPowerSetting(PowerMonitor.SupplySetting, 4, data => Check(monitor.Signal(0x8013, data), "Supply notification"));
        WithPowerSetting(Guid.Empty, 4, data => Check(!monitor.Signal(0x8013, data), "Unrelated GUID accepted"));
        WithPowerSetting(PowerMonitor.PercentageSetting, 0, data => Check(!monitor.Signal(0x8013, data), "Invalid payload accepted"));
        Check(!monitor.Signal(0x8013, 0), "Null payload accepted");
        monitor.Detach();
        Check(fake.Releases == 2, "Subscriptions not released on handle destruction");
        monitor.Attach(2);
        Check(fake.Registrations == 4 && fake.Releases == 2, "Handle recreation did not resubscribe");
        fake.Current = BatteryState.Decode(1, 128, 255);
        monitor.Refresh();
        fake.FailRead = true;
        monitor.Refresh();
        Check(!monitor.ShowIndicator, "A read failure invented a battery after confirmed absence");
        monitor.Dispose();
        before = fake.Reads;
        monitor.Refresh(); monitor.Reconcile(); monitor.Start(3);
        Check(fake.Reads == before && fake.Releases == 4 && !monitor.Signal(7, 0), "Updates/handles survived disposal");
        using var failed = new PowerMonitor(new TestPower { FailSubscribe = true });
        failed.Start(3);
        Check(failed.State.Presence == BatteryPresence.Absent, "Notification failure disabled read-only fallback");
        using var unknown = new PowerMonitor(new TestPower { FailRead = true });
        unknown.Start(4);
        Check(!unknown.ShowIndicator && unknown.State.Error != null, "Initial error invented battery presence");
    }

    private static void WithPowerSetting(Guid setting, int length, Action<nint> action)
    {
        nint data = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.Copy(setting.ToByteArray(), 0, data, 16);
            Marshal.WriteInt32(data, 16, length);
            Marshal.WriteInt32(data, 20, 99); // Ignore this payload; read the platform's authoritative snapshot.
            action(data);
        }
        finally { Marshal.FreeHGlobal(data); }
    }

    private static void PowerBroadcast(DockForm dock, int code = 10, nint data = 0) =>
        SendMessageW(dock.Handle, 0x0218, code, data);

    private static DockForm BatteryDock(string dir, TestPower fake) =>
        CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(),
            connectAudio: signal => new TestAudio { Notify = signal }, powerPlatform: fake);

    internal static void BatterySurface(string dir)
    {
        var fake = new TestPower();
        using var view = BatteryDock(dir, fake);
        view.Show();
        Application.DoEvents();
        var battery = Descendants(view).OfType<BarButton>().Single(b => b.Name == "battery");
        var sizeWithout = view.Size;
        Check(!battery.Visible && !battery.TabStop, "No-battery indicator occupies the UI/tab order");
        fake.Current = BatteryState.Decode(0, 0, 50);
        PowerBroadcast(view);
        Application.DoEvents();
        Check(battery.Visible && battery.TabStop && view.Width > sizeWithout.Width, "Adding battery did not resize the system capsule");
        foreach (string theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(view, theme, true);
            foreach (bool vertical in new[] { false, true })
            {
                view.SelectAppBarMode(vertical);
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    SetTestDpi(view, dpi);
                    if (vertical) { view.SelectAppBarMode(false); view.SelectAppBarMode(true); }
                    Application.DoEvents();
                    CheckCapsuleRegion(view, vertical);
                    var visible = Descendants(view).OfType<BarButton>().Where(b => b.Visible).ToArray();
                    foreach (var button in visible)
                    {
                        Rectangle bounds = button.RectangleToScreen(button.ClientRectangle);
                        Check(view.RectangleToScreen(view.ClientRectangle).Contains(bounds) &&
                            visible.All(other => other == button || !bounds.IntersectsWith(other.RectangleToScreen(other.ClientRectangle))),
                            $"Battery overlaps/clips {button.Name} at {dpi} DPI");
                    }
                    fake.Current = BatteryState.Decode(1, 8, 50);
                    PowerBroadcast(view); Application.DoEvents();
                    using var charging = Capture(battery);
                    fake.Current = BatteryState.Decode(0, 0, 50);
                    PowerBroadcast(view); Application.DoEvents();
                    using var discharging = Capture(battery);
                    Check(Enumerable.Range(0, charging.Width * charging.Height).Any(i =>
                        charging.GetPixel(i % charging.Width, i / charging.Width) !=
                        discharging.GetPixel(i % discharging.Width, i / discharging.Width)),
                        "Charging and discharging glyphs must differ");
                    Check(battery.AccessibleDescription!.Contains("50 %") && battery.AccessibleDescription.Contains("Descargando"),
                        "Battery accessible description lost level/state");
                    battery.PerformClick();
                    Application.DoEvents();
                    var panel = view.OwnedForms.OfType<BatteryPanel>().Single();
                    SetBatteryPanelDpi(panel, dpi);
                    Check(panel.BackColor == view.BackColor && Descendants(panel).OfType<Button>().Count() == 1,
                        "Battery panel must share presentation and contain only a working Close action");
                    Check(Descendants(panel).OfType<Label>().Any(label => label.Text == "50 %"), "Panel level");
                    fake.FailRead = true;
                    PowerBroadcast(view); Application.DoEvents();
                    Check(view.DisplayedBattery.Percent == null && Descendants(panel).OfType<Label>()
                        .Any(label => label.AccessibleRole == AccessibleRole.Alert && label.Text.Contains("Windows")), "Panel error accessibility");
                    var scroll = Descendants(panel).OfType<TableLayoutPanel>().Single();
                    panel.ClientSize = new Size(panel.ClientSize.Width, panel.LogicalToDeviceUnits(140));
                    panel.PerformLayout();
                    Check(scroll.AutoScroll && scroll.VerticalScroll.Visible, "Long battery messages must remain scrollable");
                    fake.FailRead = false;
                    fake.Current = BatteryState.Decode(0, 0, 50);
                    PowerBroadcast(view); Application.DoEvents();
                    Check(Key(panel, Keys.Escape) && !view.OwnedForms.OfType<BatteryPanel>().Any(), "Escape did not close battery panel");
                }
            }
        }
        view.SelectAppBarMode(false);
        SetTestDpi(view, (int)DesktopProbe.GetDpiForWindow(view.Handle));
        battery.PerformClick(); Application.DoEvents();
        fake.Current = BatteryState.Decode(1, 128, 255);
        PowerBroadcast(view); Application.DoEvents();
        Check(!battery.Visible && !battery.TabStop && !view.OwnedForms.OfType<BatteryPanel>().Any(), "Removal must hide indicator and close panel");
        CheckCapsuleRegion(view, false);
        view.Close();
        Check(fake.Registrations == fake.Releases, "Dock close leaked power subscriptions");
    }

    private static void SetBatteryPanelDpi(Form panel, int dpi)
    {
        var bounds = panel.Bounds;
        float scale = dpi / (float)panel.DeviceDpi;
        var rect = GCHandle.Alloc(new[] { bounds.Left, bounds.Top,
            bounds.Left + (int)Math.Round(bounds.Width * scale), bounds.Top + (int)Math.Round(bounds.Height * scale) }, GCHandleType.Pinned);
        try { SendMessageW(panel.Handle, 0x02E0, dpi | (dpi << 16), rect.AddrOfPinnedObject()); }
        finally { rect.Free(); }
        Application.DoEvents();
        Check(panel.DeviceDpi == dpi, "Battery panel did not apply simulated DPI");
    }

    internal static void BatteryLifetime(string dir)
    {
        var fake = new TestPower { Current = BatteryState.Decode(1, 8, 50) };
        using var dock = BatteryDock(dir, fake);
        dock.Show(); Application.DoEvents();
        int before = fake.Reads;
        WithPowerSetting(PowerMonitor.PercentageSetting, 4, data =>
        {
            for (int i = 0; i < 100; i++) PowerBroadcast(dock, 0x8013, data);
        });
        Application.DoEvents();
        Check(fake.Reads == before + 1 && dock.DisplayedBattery.Percent == 50, "Power messages were not coalesced or trusted their payload");
        PowerBroadcast(dock);
        PowerBroadcast(dock, 4);
        Application.DoEvents();
        Check(fake.Reads == before + 1, "Queued read ran during suspend");
        fake.Current = BatteryState.Decode(0, 0, 49);
        PowerBroadcast(dock, 18); PowerBroadcast(dock, 7);
        Application.DoEvents();
        Check(fake.Reads == before + 2 && dock.DisplayedBattery.Percent == 49, "Resume did not reconcile/coalesce");
        typeof(Control).GetMethod("RecreateHandle", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dock, null);
        Application.DoEvents();
        Check(fake.Registrations == 4 && fake.Releases == 2, "Dock handle recreation leaked/duplicated subscriptions");
        CheckCapsuleRegion(dock, false);
        var battery = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "battery");
        battery.PerformClick(); Application.DoEvents();
        Check(dock.OwnedForms.OfType<BatteryPanel>().Count() == 1, "Close fixture must include an open battery panel");
        void UpdateBattery(int i)
        {
            fake.Current = BatteryState.Decode(1, 0, (byte)(i % 101));
            PowerBroadcast(dock); Application.DoEvents();
            using var painted = Capture(battery);
        }
        for (int i = 0; i < 20; i++) UpdateBattery(i);
        using var process = Process.GetCurrentProcess();
        uint gdiBefore = DesktopProbe.GetGuiResources(process.Handle, 0);
        uint userBefore = DesktopProbe.GetGuiResources(process.Handle, 1);
        for (int i = 0; i < 400; i++) UpdateBattery(i);
        uint gdiAfter = DesktopProbe.GetGuiResources(process.Handle, 0);
        uint userAfter = DesktopProbe.GetGuiResources(process.Handle, 1);
        Check(gdiAfter <= gdiBefore + 2 && userAfter <= userBefore + 2,
            $"Battery rendering leaks GDI/USER: {gdiBefore}/{userBefore} -> {gdiAfter}/{userAfter}");
        Console.WriteLine($"  400 battery updates: GDI {gdiBefore}->{gdiAfter}, USER {userBefore}->{userAfter}");
        PowerBroadcast(dock);
        dock.Close();
        int closedReads = fake.Reads;
        Application.DoEvents();
        Check(fake.Reads == closedReads && fake.Registrations == fake.Releases, "Power updates or subscriptions survived dock close");
    }

    internal static void BatteryCoexistence(string dir)
    {
        using var dock = BatteryDock(dir, new TestPower { Current = BatteryState.Decode(0, 0, 50) });
        dock.Show(); Application.DoEvents();
        var buttons = Descendants(dock).OfType<BarButton>().ToDictionary(b => b.Name);
        void OpenBattery()
        {
            buttons["battery"].PerformClick(); Application.DoEvents();
            Check(dock.OwnedForms.OfType<BatteryPanel>().Count() == 1, "Battery panel did not open");
        }
        foreach (string target in new[] { "audio", "connections", "document-search", "local-clock" })
        {
            OpenBattery();
            buttons[target].PerformClick(); Application.DoEvents();
            Check(!dock.OwnedForms.OfType<BatteryPanel>().Any() && dock.OwnedForms.Length > 0,
                $"Battery panel conflicts with {target}");
            foreach (Form owned in dock.OwnedForms) owned.Close();
        }
        OpenBattery();
        Edit(dock, false, _ => Check(!dock.OwnedForms.OfType<BatteryPanel>().Any(), "Settings did not dismiss battery"));
        OpenBattery();
        Select(dock, "minimal-light", true);
        Check(!dock.OwnedForms.OfType<BatteryPanel>().Any(), "Theme change retained old battery presentation");
        OpenBattery();
        dock.SelectAppBarMode(true); Application.DoEvents();
        Check(!dock.OwnedForms.OfType<BatteryPanel>().Any(), "Mode change retained battery panel");
        CheckCapsuleRegion(dock, true);
        OpenBattery();
        dock.SelectAppBarMode(false); Application.DoEvents();
        Check(!dock.OwnedForms.OfType<BatteryPanel>().Any(), "Return to floating retained battery panel");
        CheckCapsuleRegion(dock, false);
    }

    internal static void BatteryKeyboard(string dir)
    {
        using var dock = BatteryDock(dir, new TestPower { Current = BatteryState.Decode(1, 8, 100) });
        dock.Show(); dock.Activate(); Application.DoEvents();
        if (GetForegroundWindow() != dock.Handle)
            throw new WindowIntegrationSmoke.DesktopUnavailable("Battery keyboard surface requires an interactively active dock; activation was not forced.");
        var battery = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "battery");
        battery.Focus();
        Check(Key(battery, Keys.Tab) && !battery.Focused && Key(dock.ActiveControl!, Keys.Shift | Keys.Tab) && battery.Focused,
            "Battery Tab/Shift+Tab order");
        Key(battery, Keys.Space, true);
        Application.DoEvents();
        var panel = dock.OwnedForms.OfType<BatteryPanel>().Single();
        var close = Descendants(panel).OfType<Button>().Single();
        CheckNativePanelFocus(close);
        Check(Key(close, Keys.Escape) && battery.Focused, "Escape must restore battery focus");
    }

    internal static void BatteryNative(string dir)
    {
        var platform = new Win32PowerPlatform();
        BatteryState state;
        try { state = platform.Read(); }
        catch (Win32Exception) { throw new WindowIntegrationSmoke.DesktopUnavailable("GetSystemPowerStatus is unavailable on this Windows environment."); }
        Check(state.Percent is null or >= 0 and <= 100, "Native percentage outside valid range");
        using var anchor = new Form();
        using var percentage = platform.Subscribe(anchor.Handle, PowerMonitor.PercentageSetting);
        using var supply = platform.Subscribe(anchor.Handle, PowerMonitor.SupplySetting);
        if (percentage == null || supply == null)
            throw new WindowIntegrationSmoke.DesktopUnavailable("Native power notification registration unavailable; reconciliation remains available.");
        Console.WriteLine($"  Native read only: presence={state.Presence}, percentage={state.Percent?.ToString() ?? "unknown"}, source={state.Supply}");
    }
}
