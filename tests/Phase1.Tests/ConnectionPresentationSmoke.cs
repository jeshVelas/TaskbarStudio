using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private static Color FocusInk(Color surface) => KeyboardIndicator.FocusInk(surface);

    private static bool IsFocusInkPixel(Color pixel, Color ink)
    {
        int distance = Math.Abs(pixel.R - ink.R) + Math.Abs(pixel.G - ink.G) + Math.Abs(pixel.B - ink.B);
        // The themes use blue focus ink. Match its channel order as well as color distance,
        // so a green Wi-Fi state change cannot be mistaken for a focus cue.
        bool sameChannelOrder = ink.R <= ink.G && ink.G <= ink.B
            ? pixel.R <= pixel.G && pixel.G <= pixel.B
            : ink.R >= ink.G && ink.G >= ink.B
                ? pixel.R >= pixel.G && pixel.G >= pixel.B
                : true;
        return sameChannelOrder && distance <= 240;
    }

    private static bool InFocusBand(int x, int y, int width, int height, int inset, int dpi)
    {
        int radius = Math.Min(KeyboardIndicator.Scale(StudioStyle.CornerRadius, dpi),
            Math.Max(1, (Math.Min(width, height) - 2 * inset - 1) / 2));
        bool onLeft = x >= inset - 1 && x <= inset + 1 && y >= inset + radius - 1 && y < height - inset - radius + 1;
        bool onRight = x >= width - inset - 2 && x <= width - inset && y >= inset + radius - 1 && y < height - inset - radius + 1;
        bool onTop = y >= inset - 1 && y <= inset + 1 && x >= inset + radius - 1 && x < width - inset - radius + 1;
        bool onBottom = y >= height - inset - 2 && y <= height - inset && x >= inset + radius - 1 && x < width - inset - radius + 1;
        return onLeft || onRight || onTop || onBottom;
    }

    private static Bitmap Capture(Control control)
    {
        var picture = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(picture, control.ClientRectangle);
        return picture;
    }

    private static int FocusFramePixels(BarButton button)
    {
        using var pixels = Capture(button);
        int inset = KeyboardIndicator.Scale(2, button.DeviceDpi);
        int count = 0;
        var ink = ((DockForm)button.FindForm()!).FocusIndicatorColor;
        for (int y = 0; y < pixels.Height; y++)
        for (int x = 0; x < pixels.Width; x++)
        {
            if (!InFocusBand(x, y, pixels.Width, pixels.Height, inset, button.DeviceDpi)) continue;
            var pixel = pixels.GetPixel(x, y);
            if (IsFocusInkPixel(pixel, ink)) count++;
        }
        return count;
    }

    private static int RemovedFocusPixels(BarButton button, Bitmap before, Bitmap after)
    {
        int inset = KeyboardIndicator.Scale(2, button.DeviceDpi);
        var ink = ((DockForm)button.FindForm()!).FocusIndicatorColor;
        int removed = 0;
        for (int y = inset - 1; y < button.Height - inset + 1; y++)
        for (int x = inset - 1; x < button.Width - inset + 1; x++)
        {
            if (!InFocusBand(x, y, button.Width, button.Height, inset, button.DeviceDpi)) continue;
            var first = before.GetPixel(x, y);
            var second = after.GetPixel(x, y);
            bool firstIsCue = IsFocusInkPixel(first, ink);
            bool secondIsCue = IsFocusInkPixel(second, ink);
            if (firstIsCue && !secondIsCue) removed++;
        }
        return removed;
    }

    private static (int Hits, int FramePixels) ReappearedFocusPixels(BarButton button, Bitmap keyboardCapture,
        Bitmap pointerBaseline, Bitmap after)
    {
        int inset = KeyboardIndicator.Scale(2, button.DeviceDpi);
        int hits = 0, framePixels = 0;
        for (int y = inset - 1; y < button.Height - inset + 1; y++)
        for (int x = inset - 1; x < button.Width - inset + 1; x++)
        {
            if (!InFocusBand(x, y, button.Width, button.Height, inset, button.DeviceDpi)) continue;
            var focused = keyboardCapture.GetPixel(x, y);
            var pointer = pointerBaseline.GetPixel(x, y);
            int frameDelta = Math.Abs(focused.R - pointer.R) + Math.Abs(focused.G - pointer.G) + Math.Abs(focused.B - pointer.B);
            if (frameDelta < 24) continue;
            framePixels++;
            var current = after.GetPixel(x, y);
            int focusMatch = Math.Abs(focused.R - current.R) + Math.Abs(focused.G - current.G) + Math.Abs(focused.B - current.B);
            if (focusMatch <= 12) hits++;
        }
        return (hits, framePixels);
    }

    internal static void PointerModeClearsWifiFocus(DockForm dock, BarButton button, int dpi, bool vertical,
        Action updateWifi)
    {
        int point = ((button.Height / 2) << 16) | (button.Width / 2);
        Bitmap FocusByKeyboard(Keys key)
        {
            button.Focus();
            dock.SetKeyboardNavigationMode(true);
            button.Invalidate();
            button.Update();
            int pixels = FocusFramePixels(button);
            Check(button.Focused && dock.KeyboardNavigationMode && pixels >= 4,
                $"Wi-Fi focus frame missing before {key} -> pointer transition at {dpi} DPI; focused={button.Focused}, " +
                $"keyboard={dock.KeyboardNavigationMode}, buttonDpi={button.DeviceDpi}, pixels={pixels}");
            return Capture(button);
        }
        Bitmap CheckPointerCueGone(string phase, Bitmap keyboardCapture)
        {
            Application.DoEvents();
            button.Invalidate();
            button.Update();
            var after = Capture(button);
            int removed = RemovedFocusPixels(button, keyboardCapture, after);
            Check(button.Focused && !dock.KeyboardNavigationMode && !button.ShowsKeyboardFocus && removed >= 4,
                $"Wi-Fi retained a keyboard frame during {phase} at {dpi} DPI; focused={button.Focused}, " +
                $"keyboard={dock.KeyboardNavigationMode}, shows={button.ShowsKeyboardFocus}, removedCuePixels={removed}");
            return after;
        }
        void CheckNoCueReappeared(string phase, Bitmap baseline, Bitmap keyboardCapture)
        {
            Application.DoEvents();
            button.Invalidate();
            button.Update();
            using var after = Capture(button);
            var reappeared = ReappearedFocusPixels(button, keyboardCapture, baseline, after);
            int requiredMatches = Math.Max(4, (int)Math.Ceiling(reappeared.FramePixels * .35));
            Check(button.Focused && !dock.KeyboardNavigationMode && !button.ShowsKeyboardFocus &&
                  reappeared.Hits < requiredMatches,
                $"Wi-Fi focus frame reappeared during {phase} at {dpi} DPI; focused={button.Focused}, " +
                $"keyboard={dock.KeyboardNavigationMode}, shows={button.ShowsKeyboardFocus}, " +
                $"framePixelMatches={reappeared.Hits}/{reappeared.FramePixels}, threshold={requiredMatches}");
        }

        using var keyboardCapture = FocusByKeyboard(Keys.Tab);
        SendMessageW(button.Handle, 0x0200, 0, point); // WM_MOUSEMOVE; hover alone changes modality
        using var pointerBaseline = CheckPointerCueGone("hover", keyboardCapture);

        var field = typeof(DockForm).GetField("toolTips", System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("Dock tooltip provider was not found");
        if (field.GetValue(dock) is not ToolTip tips)
            throw new Exception("Dock tooltip provider must be a ToolTip");
        string tip = tips.GetToolTip(button) ?? string.Empty;
        Check(tip.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase), "Wi-Fi tooltip must describe the current link state");
        tips.Show(tip, button, new Point(button.Width / 2, button.Height), 900);
        CheckNoCueReappeared("tooltip display", pointerBaseline, keyboardCapture);
        updateWifi(); // Route through ConnectionSession.Changed -> QueueLink -> RenderLink.
        CheckNoCueReappeared("Wi-Fi callback while pointer remains over the button", pointerBaseline, keyboardCapture);
        tips.Hide(button);

        foreach (var key in new[] { Keys.Tab, Keys.Shift | Keys.Tab, vertical ? Keys.Down : Keys.Right })
        {
            using var cue = FocusByKeyboard(key);
            SendMessageW(button.Handle, 0x0201, 1, point); // WM_LBUTTONDOWN, no WM_LBUTTONUP/action
            CheckPointerCueGone($"mouse press after {key}", cue);
            SendMessageW(button.Handle, 0x001F, 0, 0); // WM_CANCELMODE; do not invoke the real network panel
        }

        using var restoredCue = FocusByKeyboard(Keys.Tab);
        Check(Key(button, Keys.Tab) && dock.KeyboardNavigationMode,
            "Tab must restore keyboard focus indication after pointer interaction");
        dock.SetKeyboardNavigationMode(false);
    }

    internal static void CheckFocusFrame(Control control)
    {
        Check(control.Focused, $"Focus missing on {control.Name}");
        if (control.FindForm() is DockForm dock) dock.SetKeyboardNavigationMode(true);
        control.Invalidate();
        control.Update();
        using var pixels = Capture(control);
        var inset = KeyboardIndicator.Scale(2, control.DeviceDpi);
        var expected = control.FindForm() is DockForm owner ? owner.FocusIndicatorColor : FocusInk(control.BackColor);
        Rectangle inkBounds = Rectangle.Empty;
        int inkPixels = 0;
        for (int y = 0; y < pixels.Height; y++)
        for (int x = 0; x < pixels.Width; x++)
        {
            var pixel = pixels.GetPixel(x, y);
            if (Math.Abs(pixel.R - expected.R) + Math.Abs(pixel.G - expected.G) + Math.Abs(pixel.B - expected.B) > 160) continue;
            var point = new Rectangle(x, y, 1, 1);
            inkBounds = inkBounds.IsEmpty ? point : Rectangle.Union(inkBounds, point);
            inkPixels++;
        }
        Check(inkPixels >= 12 && inkBounds.Left >= inset - 1 && inkBounds.Top >= inset - 1 &&
            inkBounds.Right <= control.Width - inset + 1 && inkBounds.Bottom <= control.Height - inset + 1 &&
            inkBounds.Width >= control.Width - 2 * inset - 10 &&
            inkBounds.Height >= control.Height - 2 * inset -
                (control is BarButton { Tag: GroupBarItem } ? KeyboardIndicator.Scale(7, control.DeviceDpi) : 0) - 10,
            $"Missing, clipped or out-of-bounds focus frame on {control.Name}: pixels={inkPixels}, bounds={inkBounds}, expected={expected}, " +
            $"focused={control.Focused}, keyboard={((control.FindForm() as DockForm)?.KeyboardNavigationMode)}");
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
            KeyboardIndicator.DrawForSurface(g, new Rectangle(0, 0, size, size), surface, dpi);
            int inset = KeyboardIndicator.Scale(2, dpi);
            int Difference(Color first, Color second) => Math.Abs(first.R - second.R) +
                Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B);
            var ink = FocusInk(surface);
            var topPixel = bitmap.GetPixel(size/2, inset);
            var leftPixel = bitmap.GetPixel(inset, size/2);
            var interiorPixel = bitmap.GetPixel(size/2, inset * 2);
            Check(Difference(topPixel, ink) <= 240 && Difference(leftPixel, ink) <= 240 &&
                Difference(interiorPixel, surface) <= 12,
                $"Focus geometry at {dpi} DPI; surface={surface}, ink={ink}, top={topPixel}, left={leftPixel}, interior={interiorPixel}");
        }

        Check(WifiService.Interpret(1) == WifiLink.Connected && WifiService.Interpret(4) == WifiLink.Disconnected &&
            WifiService.Interpret(55) == WifiLink.Unavailable, "WLAN state interpretation");
        var wifi = new FakeWifi { State = new([Disconnected with { Link = WifiLink.Connected }]) };
        var ethernet = new FakeAdapters { State = new("desconectado", []) };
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
        WaitForSearch(() => button.Image != null);
        var baseArtwork = button.Image;
        foreach (var link in new[] { WifiLink.Connected, WifiLink.Disconnected, WifiLink.Unavailable, WifiLink.RadioOff, WifiLink.Changing })
        {
            Set(link, Disconnected with { Link = link });
            Check(button.Image == baseArtwork && button.Parent?.Name == "system-zone",
                "Link update replaced the cached Wi-Fi icon or left the system zone");
            using var pixels = Capture(button);
            var pattern = new System.Text.StringBuilder();
            for (int y = pixels.Height/2; y < pixels.Height; y++)
            for (int x = pixels.Width/2; x < pixels.Width; x++) pattern.Append(pixels.GetPixel(x,y).ToArgb()).Append(',');
            Check(badges.Add(pattern.ToString()), $"Dock painted indistinguishable badge for {link}");
        }
        Set(WifiLink.Disconnected, Disconnected);
        string EthernetBadge()
        {
            using var pixels = Capture(button);
            var pattern = new System.Text.StringBuilder();
            for (int y = 0; y < Math.Min(16, pixels.Height); y++)
            for (int x = 0; x < Math.Min(16, pixels.Width); x++) pattern.Append(pixels.GetPixel(x, y).ToArgb()).Append(',');
            return pattern.ToString();
        }
        string ethernetDown = EthernetBadge();
        ethernet.State = new("conectado", []);
        wifi.Notify(new(WifiEventKind.Changed));
        WaitForSearch(() => dock.DisplayedEthernet == "conectado" && dock.DisplayedLink == WifiLink.Disconnected);
        string ethernetUp = EthernetBadge();
        Check(ethernetDown != ethernetUp && button.AccessibleDescription!.Contains("Ethernet: conectado") &&
            button.AccessibleDescription.Contains("acceso a Internet no comprobado"),
            "Ethernet changes were hidden by the Wi-Fi badge or implied Internet access");
        ethernet.State = new("deshabilitado", []);
        wifi.Notify(new(WifiEventKind.Changed));
        WaitForSearch(() => dock.DisplayedEthernet == "deshabilitado");
        string ethernetDisabled = EthernetBadge();
        ethernet.State = new("estado indeterminado", []);
        wifi.Notify(new(WifiEventKind.Changed));
        WaitForSearch(() => dock.DisplayedEthernet == "estado indeterminado");
        Check(EthernetBadge() != ethernetDisabled, "Unknown Ethernet state was not distinguished");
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
                CheckNativePanelFocus(cancel);
                Key(cancel, Keys.Tab, dispatch: true);
                CheckNativePanelFocus(yes);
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
