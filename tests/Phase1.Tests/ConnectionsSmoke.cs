using System.Diagnostics;
using System.Runtime.InteropServices;
using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private static readonly Guid WifiId = new("fe4e41ec-580f-4035-b708-02a0d2d2b353");
    private static readonly WifiNetwork Saved = new(new(WifiId, "416263", 1, 7, 4, "test-profile"), 76, true);
    private static readonly WifiNetwork Unsaved = new(new(WifiId, "446566", 1, 7, 4, ""), 55, false);
    private static WifiAdapter Disconnected => new(WifiId, "Wi-Fi de prueba", WifiLink.Disconnected,
        null, null, null, [Saved, Unsaved]);

    private sealed class FakeAdapters : IAdapterReader
    {
        internal volatile AdapterSummary State = new("conectado", []);
        internal bool Released;
        public AdapterSummary Read() => State;
        public void Dispose() => Released = true;
    }
    private sealed class FakeWifi : IWifiService
    {
        internal volatile WifiView State = new([Disconnected]);
        internal Action<WifiEvent> Notify = _ => { };
        internal int Writes, Scans;
        internal bool Released;
        internal int BasicReads, DetailReads;
        public WifiView Read(bool retryAccess = false, bool details = true)
        {
            if (details) Interlocked.Increment(ref DetailReads);
            else Interlocked.Increment(ref BasicReads);
            return State;
        }
        public void Connect(WifiTarget target)
        {
            Check(target == Saved.Target, "Unexpected wireless target");
            Interlocked.Increment(ref Writes);
        }
        public void Scan(Guid id) { Check(id == WifiId, "Scan interface"); Interlocked.Increment(ref Scans); }
        public void Dispose() => Released = true;
    }

    internal static void NetworkList()
    {
        Check(NetworkAdapters.PhysicalLink(1, 1) == WifiLink.Connected &&
            NetworkAdapters.PhysicalLink(1, 2) == WifiLink.Disconnected &&
            NetworkAdapters.PhysicalLink(2, 0) == WifiLink.RadioOff &&
            NetworkAdapters.PhysicalLink(1, 0) == WifiLink.Unavailable &&
            NetworkAdapters.PhysicalLink(3, 2) == WifiLink.Unavailable, "IP Helper media/admin states");
        var physical = Disconnected with { Link = WifiLink.Connected, Networks = [] };
        var missing = physical with { Id = Guid.NewGuid() };
        var combined = new WifiView([Disconnected]).WithPhysicalLinks([physical, missing]);
        Check(combined.Adapters.Length == 2 && combined.Adapters[0].Link == WifiLink.Disconnected && combined.Preferred == missing,
            "Fallback overrode a known WLAN state or lost a second physical adapter");
        var restricted = Disconnected with { Link = WifiLink.Unavailable, Denied = true, Networks = [] };
        var basic = new WifiView([restricted]).WithPhysicalLinks([physical]).Adapters.Single();
        Check(basic.Link == WifiLink.Connected && basic.Denied && basic.Networks.Length == 0,
            "Missing WLAN state lost physical link or permission restriction");
        Check(Marshal.SizeOf<WlanApi.InterfaceInfo>() == 532 && Marshal.SizeOf<WlanApi.Available>() == 628 &&
            Marshal.SizeOf<WlanApi.Profile>() == 516 && Marshal.SizeOf<WlanApi.ConnectionParameters>() == 40 &&
            Marshal.OffsetOf<WlanApi.Current>("Signal").ToInt32() == 576 &&
            Marshal.OffsetOf<WlanApi.ConnectionResult>("Reason").ToInt32() == 560, "SDK x64 record layout");
        var row = new WlanApi.Available { Profile = "test-profile", Ssid = new() { Length = 3, Bytes = [65, 98, 99] },
            Flags = 2, BssType = 1, CanConnect = 1, Auth = 7, Cipher = 4, Signal = 76 };
        var noProfile = row;
        noProfile.Flags = 0;
        var list = WifiService.Networks(WifiId, [noProfile, row, row], ["test-profile"], true);
        Check(list.SequenceEqual([Saved]), "Duplicate visible networks or lost compatible profile");
        Check(!WifiService.Networks(WifiId, [row], [], true).Single().CanConnect &&
            !WifiService.Networks(WifiId, [row], ["test-profile"], false).Single().CanConnect, "Missing profile or subscription");
        Check(WifiNetwork.DisplayName("") == "Red oculta" && WifiNetwork.DisplayName("FF").Contains("FF") &&
            WifiNetwork.DisplayName("0009").Contains("0009") && WifiNetwork.DisplayName("416263") == "Abc", "SSID display");
    }

    internal static void NetworkSession()
    {
        var wifi = new FakeWifi();
        var adapters = new FakeAdapters();
        using var session = new ConnectionSession(_ => adapters, signal => { wifi.Notify = signal; return wifi; }, panelOpen: true);
        void Wait(Func<bool> condition) => Check(SpinWait.SpinUntil(condition, 5000), "Network state transition timed out");
        void Set(params WifiAdapter[] list)
        {
            wifi.State = new(list);
            wifi.Notify(new(WifiEventKind.Changed));
            Wait(() => session.View.Wifi == wifi.State);
        }
        var shown = Disconnected;
        Wait(() => session.View.Wifi == wifi.State);
        Check(session.View.Adapters.Ethernet == "conectado" && wifi.Writes == 0 && wifi.Scans == 0, "Startup modified network");
        Check(!session.Connect(Unsaved, shown), "Unsaved profile accepted");
        adapters.State = new("desconectado", []);
        Set();
        Check(session.View.Adapters == adapters.State && session.View.Wifi.Adapters.Length == 0, "Missing adapter / Ethernet");
        Set(shown with { Networks = [] });
        Check(session.View.Wifi.Adapters.Single().Networks.Length == 0, "Empty list");
        Set(shown with { Denied = true, Networks = [] });
        Check(!session.Connect(Saved, session.View.Wifi.Adapters.Single()), "Location denial allowed connect");
        Set(shown);
        // Change the actual state without delivering its notification before the click.
        wifi.State = new([shown with { Id = Guid.NewGuid() }]);
        Check(session.Connect(Saved, shown), "Selection not queued");
        Wait(() => !session.View.Busy && session.View.Status.Contains("cambió"));
        Check(wifi.Writes == 0, "Switched interface received stale request");
        Set(shown);
        wifi.State = new([shown with { Networks = [Unsaved] }]);
        Check(session.Connect(Saved, shown), "Missing profile revalidation setup");
        Wait(() => session.View.Wifi == wifi.State);
        Check(wifi.Writes == 0, "Removed profile used");
        Set(shown);
        Check(session.RefreshNetworks(WifiId), "Manual refresh rejected");
        Wait(() => wifi.Scans == 1);
        wifi.Notify(new(WifiEventKind.ScanComplete, WifiId));
        Wait(() => session.View.Status == "Lista actualizada." && !session.View.Busy);
        Check(session.Connect(Saved, shown) && !session.Connect(Saved, shown), "Duplicate connection");
        Wait(() => wifi.Writes == 1 && session.View.Pending == Saved.Target);
        wifi.Notify(new(WifiEventKind.Completed, Guid.NewGuid(), Saved.Target.Profile, Saved.Target.Ssid));
        var connected = shown with { Link = WifiLink.Connected, CurrentSsid = Saved.Target.Ssid, CurrentProfile = Saved.Target.Profile };
        Set(connected);
        Check(session.View.Pending != null, "Foreign notification confirmed connection");
        wifi.Notify(new(WifiEventKind.Completed, WifiId, Saved.Target.Profile, Saved.Target.Ssid));
        Wait(() => session.View.Status == "Conexión verificada." && !session.View.Busy);
        Set(shown);
        Check(!session.View.Status.Contains("verificada"), "Disconnect retained a stale success message");
        Check(session.Connect(Saved, shown), "Retry rejected");
        Wait(() => wifi.Writes == 2);
        wifi.Notify(new(WifiEventKind.Failed, WifiId, Saved.Target.Profile, Saved.Target.Ssid));
        Wait(() => session.View.Status.Contains("falló") && !session.View.Busy);
        Check(session.Connect(Saved, shown), "New selection rejected");
        Wait(() => wifi.Writes == 3);
        Set();
        Check(!session.View.Busy, "Removed adapter left pending connection");
        Set(shown);
        Check(session.Connect(Saved, shown), "Close during connection setup");
        Wait(() => wifi.Writes == 4);
        session.Dispose();
        Wait(() => session.Completion.IsCompletedSuccessfully);
        wifi.Notify(new(WifiEventKind.Completed, WifiId, Saved.Target.Profile, Saved.Target.Ssid));
        Check(wifi.Released && adapters.Released && !session.Connect(Saved, shown), "Resources or write after close");
        using var timed = new ConnectionSession(_ => new FakeAdapters(), _ => new FakeWifi(), TimeSpan.FromMilliseconds(50), panelOpen: true);
        Wait(() => timed.View.Wifi.Adapters.Length == 1);
        Check(timed.Connect(Saved, timed.View.Wifi.Adapters.Single()), "Timeout setup");
        Wait(() => !timed.View.Busy && timed.View.Status.Contains("agotado"));
    }

    internal static void NetworkSurface(string dir)
    {
        var wifi = new FakeWifi();
        string? uri = null;
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(), windowsSettings: new WindowsSettings(s => Volatile.Write(ref uri, s)),
            connectAudio: signal => new TestAudio { Notify = signal },
            startConnections: () => new(_ => new FakeAdapters(), signal => { wifi.Notify = signal; return wifi; }));
        dock.Show();
        dock.Activate();
        Button DockButton(string id) => Descendants(dock).OfType<Button>().Single(b => b.Name == id);
        var button = DockButton("connections");
        Application.DoEvents();
        if (DockSmoke.GetForegroundWindow() != dock.Handle)
            throw new WindowIntegrationSmoke.DesktopUnavailable(
                "Connection keyboard surface requires an interactively active dock; foreground activation was not forced.");
        ConnectionsPanel Open()
        {
            button.Focus();
            Key(button, Keys.Space, dispatch: true);
            var panel = dock.OwnedForms.OfType<ConnectionsPanel>().Single();
            WaitForSearch(() => panel.Session?.View.Wifi.Adapters.Length == 1 && Descendants(panel).OfType<ListBox>().Single().Items.Count == 2);
            return panel;
        }
        foreach (var (vertical, switchTheme) in new[] { (false, false), (true, false), (true, true), (false, false) })
        {
            if (switchTheme) Edit(dock, true, dialog => { NameProfile(dialog, "&Crear…", "Redes"); SelectTheme(dialog, "minimal-light"); });
            dock.SelectAppBarMode(vertical);
            button.Focus();
            CheckFocusFrame(button);
            Check(Key(button, Keys.Tab) && DockButton("audio").Focused, "Tab from Wi-Fi to audio");
            Check(Key(DockButton("audio"), Keys.Shift | Keys.Tab) && button.Focused,
                "Shift+Tab from audio to Wi-Fi");
            Check(Key(button, Keys.Tab) && DockButton("audio").Focused &&
                Key(DockButton("audio"), Keys.Tab) && DockButton("system-settings").Focused,
                "Tab order through system controls");
            DockButton("audio").PerformClick();
            var audio = dock.OwnedForms.OfType<AudioPanel>().Single();
            var panel = Open();
            var list = Descendants(panel).OfType<ListBox>().Single();
            var join = Descendants(panel).OfType<Button>().Single(b => b.Text == "Conectar");
            Check(audio.IsDisposed && panel.BackColor == dock.BackColor && !panel.Bounds.IntersectsWith(dock.Bounds) &&
                Screen.FromControl(button).WorkingArea.Contains(panel.Bounds) && list.AccessibilityObject.Name == "Redes disponibles" &&
                !join.Enabled, "Placement, theme, coexistence or implicit selection");
            list.Focus();
            Key(list, Keys.Down, dispatch: true);
            WaitForSearch(() => list.SelectedIndex >= 0);
            list.SelectedIndex = 0;
            Key(list, Keys.Down, dispatch: true);
            Check(list.SelectedIndex == 1, "Arrow did not move row selection");
            using (var picture = Capture(list))
            {
                var row = list.GetItemRectangle(1);
                // Native list borders add an offset to DrawToBitmap's client image.
                int left = row.Left + list.LogicalToDeviceUnits(2);
                int top = row.Top + list.LogicalToDeviceUnits(2);
                var ink = FocusInk(SystemColors.Highlight).ToArgb();
                Check(Enumerable.Range(0, 5).Any(i => picture.GetPixel(left + i, row.Top + row.Height/2).ToArgb() == ink) &&
                    Enumerable.Range(0, 5).Any(i => picture.GetPixel(row.Width/2, top + i).ToArgb() == ink), "Selected row missing outline");
            }
            Check(!join.Enabled, "Unsaved network enabled");
            list.SelectedIndex = 0;
            Check(Key(list, Keys.Tab) && join.Focused, "Tab to connect");
            CheckNativePanelFocus(join);
            wifi.State = new([Disconnected with { Link = WifiLink.Connected, CurrentProfile = "otro", CurrentSsid = "41",
                Networks = [Unsaved, Saved with { Signal = 92 }] }]);
            wifi.Notify(new(WifiEventKind.Changed));
            WaitForSearch(() => join.Text.StartsWith("Cambiar"));
            Check(list.SelectedIndex == 1 && ((WifiNetwork)list.SelectedItem!).Target == Saved.Target,
                "Reordered signal update moved the keyboard selection");
            CheckNativePanelFocus(join);
            int prior = wifi.Writes;
            CheckSwitchDialog(join);
            Check(wifi.Writes == prior, "Cancel submitted a connection");
            wifi.State = new([Disconnected]);
            wifi.Notify(new(WifiEventKind.Changed));
            WaitForSearch(() => join.Text == "Conectar");
            int writes = wifi.Writes;
            Key(join, Keys.Enter, dispatch: true);
            WaitForSearch(() => wifi.Writes == writes + 1);
            wifi.Notify(new(WifiEventKind.Failed, WifiId, Saved.Target.Profile, Saved.Target.Ssid));
            wifi.State = new([Disconnected with { Networks = [], Denied = true }]);
            wifi.Notify(new(WifiEventKind.Changed));
            var privacy = Descendants(panel).OfType<Button>().Single(b => b.Text.Contains("Privacidad"));
            WaitForSearch(() => privacy.Visible && !join.Enabled && list.Items.Count == 0);
            privacy.PerformClick();
            WaitForSearch(() => Volatile.Read(ref uri) == WindowsSettings.Location);
            uri = null;
            int basic = wifi.BasicReads;
            Check(Key(privacy, Keys.Escape) && panel.IsDisposed && button.Focused, "Escape/focus/cleanup");
            WaitForSearch(() => wifi.BasicReads > basic);
            wifi.State = new([Disconnected]);
        }
        var last = Open();
        DockButton("local-clock").PerformClick();
        Check(last.IsDisposed && dock.OwnedForms.OfType<CalendarPopup>().Any(), "Calendar coexistence");
        last = Open();
        DockButton("audio").PerformClick();
        Check(last.IsDisposed && dock.OwnedForms.OfType<AudioPanel>().Any(), "Audio coexistence");
        last = Open();
        DockButton("system-settings").PerformClick();
        Check(last.IsDisposed && DockButton("system-settings").ContextMenuStrip!.Visible, "Windows Settings coexistence");
        DockButton("system-settings").ContextMenuStrip!.Close();
        last = Open();
        DockButton("document-search").PerformClick();
        Check(last.IsDisposed, "Search coexistence");
        dock.OwnedForms.OfType<DocumentSearchForm>().Single().Close();
        last = Open();
        TraySetting(dock, true);
        Check(last.IsDisposed, "Profile editor left the panel open");
        last = Open();
        dock.TrayIcon!.Menu.Show(dock.Location);
        Check(last.IsDisposed, "Tray menu coexistence");
        dock.TrayIcon.Menu.Close();
        last = Open();
        var remaining = last.Session!;
        dock.Close();
        Check(last.IsDisposed && remaining.Completion.Wait(5000) && wifi.Released, "Dock close left workers");
    }

    internal static void ReadConnections(string dir)
    {
        using var adapters = new NetworkAdapters(() => { });
        using var wifi = new WifiService(_ => { }, basicOnly: true);
        var state = wifi.Read();
        var rc = WlanApi.WlanOpenHandle(2, 0, out _, out var client);
        using (client)
        {
            if (rc == 0)
            {
                rc = WlanApi.WlanEnumInterfaces(client, 0, out var buffer);
                if (rc == 0)
                {
                    var rows = WlanApi.List<WlanApi.InterfaceInfo>(rc, buffer);
                    Console.WriteLine($"WLAN raw states=[{string.Join(",", rows.Select(r => r.State))}]");
                }
            }
            if (rc != 0) Console.WriteLine($"WLAN raw query error={rc}");
        }
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            startConnections: () => new(wifi: signal => new WifiService(signal, basicOnly: true)));
        dock.Show();
        Descendants(dock).OfType<Button>().Single(b => b.Name == "connections").PerformClick();
        var panel = dock.OwnedForms.OfType<ConnectionsPanel>().Single();
        WaitForSearch(() => panel.Session?.View is { Loading: false, PanelVersion: 1 } &&
            Descendants(panel).OfType<Label>().Single(l => l.AccessibleName == "Estado Wi-Fi").Text.StartsWith("Wi-Fi"));
        var session = panel.Session!.View;
        var label = Descendants(panel).OfType<Label>().Single(l => l.AccessibleName == "Estado Wi-Fi").Text;
        Check(session.DockLink == dock.DisplayedLink, "Dock disagrees with live session");
        if (state.Adapters.Any(a => a.Link == WifiLink.Connected))
            Check(session.Wifi.Preferred?.Link == WifiLink.Connected && label == "Wi-Fi · conectado" &&
                dock.DisplayedLink == WifiLink.Connected, "Connected link lost between native read and presentation");
        Console.WriteLine($"Session={session.DockLink}; basic panel={label}; dock={dock.DisplayedLink}");
        var links = adapters.Read();
        Console.WriteLine($"Windows build={Environment.OSVersion.Version.Build}; Ethernet={links.Ethernet}; physical Wi-Fi=[{string.Join(",", links.PhysicalWifi.Select(a => a.Link))}]; WLAN interfaces={state.Adapters.Length}; " +
            $"link states={string.Join(",", state.Adapters.Select(a => a.Link))}; WLAN status={state.Error ?? "OK"}");
    }

    private sealed class MeasuredWifi(Action<WifiEvent> notify) : IWifiService
    {
        private readonly WifiService source = new(notify, basicOnly: true);
        internal int Reads;
        public WifiView Read(bool retryAccess = false, bool details = true)
        {
            Interlocked.Increment(ref Reads);
            return source.Read(retryAccess, details);
        }
        public void Scan(Guid id) => throw new InvalidOperationException("Read-only measurement");
        public void Connect(WifiTarget target) => throw new InvalidOperationException("Read-only measurement");
        public void Dispose() => source.Dispose();
    }

    private sealed class MeasuredAdapters(Action notify) : IAdapterReader
    {
        private readonly NetworkAdapters source = new(notify);
        internal int Reads;
        public AdapterSummary Read() { Interlocked.Increment(ref Reads); return source.Read(); }
        public void Dispose() => source.Dispose();
    }

    internal static void MeasureConnections(string dir)
    {
        MeasuredWifi? wlan = null;
        MeasuredAdapters? adapters = null;
        int notices = 0, changes = 0, paints = 0, starts = 0;
        ConnectionSession? observer = null;
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            startConnections: () =>
            {
                starts++;
                return observer = new(signal => adapters = new(() => { Interlocked.Increment(ref changes); signal(); }),
                    signal => wlan = new(e => { Interlocked.Increment(ref notices); signal(e); }));
            });
        dock.Paint += (_, _) => paints++;
        using var process = Process.GetCurrentProcess();
        Exception? failure = null;
        dock.Shown += async (_, _) =>
        {
            try
            {
                var button = Descendants(dock).OfType<Button>().Single(b => b.Name == "connections");
                ConnectionsPanel Open()
                {
                    button.PerformClick();
                    var panel = dock.OwnedForms.OfType<ConnectionsPanel>().Single();
                    panel.Paint += (_, _) => paints++;
                    WaitForSearch(() => panel.Session?.View is { PanelVersion: var v } && (v & 1) == 1);
                    return panel;
                }
                async Task Close(ConnectionsPanel panel)
                {
                    var session = panel.Session!;
                    panel.Close();
                    var deadline = Stopwatch.StartNew();
                    while ((session.View.PanelVersion & 1) != 0 && deadline.ElapsedMilliseconds < 5000) await Task.Delay(15);
                    Check((session.View.PanelVersion & 1) == 0, "Detail session did not close");
                }
                async Task Sample(string label)
                {
                    await Task.Delay(400);
                    process.Refresh();
                    var cpu = process.TotalProcessorTime;
                    var jit = System.Runtime.JitInfo.GetCompilationTime();
                    long methods = System.Runtime.JitInfo.GetCompiledMethodCount();
                    var counters = (wlan!.Reads, adapters!.Reads, notices, changes, paints);
                    var timer = Stopwatch.StartNew();
                    await Task.Delay(2000);
                    process.Refresh();
                    Console.WriteLine($"{label} wlan_reads={wlan.Reads-counters.Item1} adapter_reads={adapters.Reads-counters.Item2} wlan_events={notices-counters.notices} adapter_events={changes-counters.changes} form_paints={paints-counters.paints}");
                    Console.WriteLine(FormattableString.Invariant(
                        $"{label} ms={timer.ElapsedMilliseconds} cpu_ms={(process.TotalProcessorTime - cpu).TotalMilliseconds:F1} jit_ms={(System.Runtime.JitInfo.GetCompilationTime()-jit).TotalMilliseconds:F1} methods={System.Runtime.JitInfo.GetCompiledMethodCount()-methods} private_MiB={process.PrivateMemorySize64 / 1048576d:F2} ws_MiB={process.WorkingSet64 / 1048576d:F2} handles={process.HandleCount} threads={process.Threads.Count} gdi={DesktopProbe.GetGuiResources(process.Handle, 0)} user={DesktopProbe.GetGuiResources(process.Handle, 1)}"));
                }
                await Close(Open());
                await Sample("Closed warm");
                var panel = Open();
                await Sample("Open idle");
                await Close(panel);
                for (int i = 0; i < 10; i++) await Close(Open());
                await Sample("Closed after ten cycles");
            }
            catch (Exception e) { failure = e; }
            finally { dock.Close(); }
        };
        Application.Run(dock);
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        Check(starts == 1 && observer!.Completion.Wait(5000), "Observer was duplicated or failed to finish");
    }
}
