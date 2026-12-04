using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private static Color FocusInk(Color surface) => surface.GetBrightness() < 0.5f ? Color.White : Color.Black;

    private static Bitmap Capture(Control control)
    {
        var picture = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(picture, control.ClientRectangle);
        return picture;
    }

    internal static void CheckFocusFrame(Control control)
    {
        Check(control.Focused, $"Focus missing on {control.Name}");
        using var pixels = Capture(control);
        var inset = KeyboardIndicator.Scale(2, control.DeviceDpi);
        var expected = FocusInk(control.BackColor).ToArgb();
        Check(pixels.GetPixel(control.Width / 2, inset).ToArgb() == expected &&
            pixels.GetPixel(inset, control.Height / 2).ToArgb() == expected, $"Missing focus frame on {control.Name}");
    }

    internal static void LinkPresentation(string dir)
    {
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        foreach (var surface in new[] { Color.FromArgb(42, 42, 42), Color.WhiteSmoke })
        {
            var size = KeyboardIndicator.Scale(34, dpi);
            using var bitmap = new Bitmap(size, size);
            using var g = Graphics.FromImage(bitmap);
            g.Clear(surface);
            KeyboardIndicator.Draw(g, new Rectangle(0, 0, size, size), surface, dpi);
            int inset = KeyboardIndicator.Scale(2, dpi);
            var ink = FocusInk(surface).ToArgb();
            Check(bitmap.GetPixel(size/2, inset).ToArgb() == ink && bitmap.GetPixel(inset, size/2).ToArgb() == ink &&
                bitmap.GetPixel(size/2, inset * 2).ToArgb() == surface.ToArgb(), $"Focus geometry at {dpi} DPI");
        }

        Check(WifiService.Interpret(1) == WifiLink.Connected && WifiService.Interpret(4) == WifiLink.Disconnected &&
            WifiService.Interpret(55) == WifiLink.Unavailable, "WLAN state interpretation");
        var wifi = new FakeWifi { State = new([Disconnected with { Link = WifiLink.Connected }]) };
        var ethernet = new FakeAdapters();
        int starts = 0;
        ConnectionSession? session = null;
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir), startConnections: () =>
        {
            starts++;
            session = new(_ => ethernet, signal => { wifi.Notify = signal; return wifi; });
            Check(SpinWait.SpinUntil(() => !session.View.Loading, 4000), "Missing initial publication");
            return session; // First read deliberately finishes before the dock subscribes.
        });
        dock.Show();
        WaitForSearch(() => session?.View.Loading == false);
        var button = Descendants(dock).OfType<Button>().Single(b => b.Name == "connections");
        Check(dock.DisplayedLink == WifiLink.Connected, "Dock missed the initial connected snapshot");
        var other = Disconnected with { Id = Guid.NewGuid(), Name = "Otro", Link = WifiLink.Connected, Denied = true, Networks = [] };
        void Set(WifiLink expected, params WifiAdapter[] all)
        {
            wifi.State = new(all);
            wifi.Notify(new(WifiEventKind.Changed));
            WaitForSearch(() => session!.View.Wifi == wifi.State && dock.DisplayedLink == expected);
        }
        var badges = new HashSet<string>();
        foreach (var link in new[] { WifiLink.Connected, WifiLink.Disconnected, WifiLink.Unavailable, WifiLink.RadioOff, WifiLink.Changing })
        {
            Set(link, Disconnected with { Link = link });
            using var pixels = Capture(button);
            var pattern = new System.Text.StringBuilder();
            for (int y = pixels.Height/2; y < pixels.Height; y++)
            for (int x = pixels.Width/2; x < pixels.Width; x++) pattern.Append(pixels.GetPixel(x,y).ToArgb()).Append(',');
            Check(badges.Add(pattern.ToString()), $"Dock painted indistinguishable badge for {link}");
        }
        Set(WifiLink.Unavailable);
        Set(WifiLink.Connected, Disconnected, other);
        Check(wifi.DetailReads == 0 && wifi.Writes == 0 && wifi.Scans == 0, "Closed panel accessed details or wrote");
        button.PerformClick();
        var panel = dock.OwnedForms.OfType<ConnectionsPanel>().Single();
        var combo = Descendants(panel).OfType<ComboBox>().Single();
        var label = Descendants(panel).OfType<Label>().Single(l => l.AccessibleName == "Estado Wi-Fi");
        WaitForSearch(() => combo.SelectedIndex == 1 && label.Text == "Wi-Fi · conectado");
        Check(Descendants(panel).OfType<Button>().Single(b => b.Text.StartsWith("Privacidad")).Visible, "Location denial hid link");
        combo.SelectedIndex = 0;
        Set(WifiLink.Connected, other, Disconnected);
        WaitForSearch(() => combo.SelectedIndex == 1 && label.Text.Contains("desconectado"));
        Set(WifiLink.Connected, other);
        WaitForSearch(() => combo.SelectedIndex == 0 && label.Text == "Wi-Fi · conectado");
        var physical = other with { Denied = false, Error = "Solo enlace físico" };
        ethernet.State = new("desconectado", [physical]);
        wifi.State = new([], "Windows denegó el acceso al servicio Wi-Fi.");
        wifi.Notify(new(WifiEventKind.Changed));
        WaitForSearch(() => session!.View.Wifi.Error == wifi.State.Error && combo.SelectedIndex == 0 &&
            label.Text == "Wi-Fi · conectado" && dock.DisplayedLink == WifiLink.Connected &&
            button.AccessibleDescription!.Contains("denegó"));
        Check(session!.View.Wifi.Adapters.Single().Id == physical.Id && wifi.Writes == 0 && wifi.Scans == 0,
            "Physical link lost its identity or triggered an operation");
        ethernet.State = new("conectado", []);
        panel.Close();
        WaitForSearch(() => (session!.View.PanelVersion & 1) == 0);
        int reads = wifi.DetailReads;
        Set(WifiLink.Disconnected, Disconnected);
        dock.Close();
        Check(session!.Completion.Wait(4000) && starts == 1 && wifi.Released && ethernet.Released && reads == wifi.DetailReads,
            "Duplicated subscriptions, detailed read after close, or unfinished observer");
    }

    private static void CheckSwitchDialog(Button join)
    {
        Exception? failure = null;
        using var timer = new System.Windows.Forms.Timer { Interval = 60 };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.OpenForms.Cast<Form>().SingleOrDefault(f => f.Text == "Cambiar de red");
            if (dialog == null) return;
            timer.Stop();
            try
            {
                var cancel = Descendants(dialog).OfType<Button>().Single(b => b.Text == "Cancelar");
                var yes = Descendants(dialog).OfType<Button>().Single(b => b.Text == "Cambiar de red");
                CheckFocusFrame(cancel);
                Key(cancel, Keys.Tab, dispatch: true);
                CheckFocusFrame(yes);
                Key(yes, Keys.Escape, dispatch: true);
            }
            catch (Exception e) { failure = e; }
            finally { if (!dialog.IsDisposed) dialog.Close(); }
        };
        timer.Start();
        join.PerformClick();
        if (failure != null) throw failure;
        Check(!timer.Enabled, "Confirmation not displayed");
    }
}
