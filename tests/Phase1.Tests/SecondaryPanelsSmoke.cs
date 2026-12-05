using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private static void CheckNativePanelFocus(Button button)
    {
        Check(button.Focused, "Native panel button must retain real keyboard focus");
        // Toggle only this test control's native UI cue; never change system preferences.
        SendMessageW(button.Handle, 0x0128, (1 << 16) | 1, 0); // WM_UPDATEUISTATE, hide focus
        using var hidden = Capture(button);
        SendMessageW(button.Handle, 0x0128, (1 << 16) | 2, 0); // show focus
        using var shown = Capture(button);
        Check(Enumerable.Range(0, shown.Width * shown.Height).Any(i =>
                hidden.GetPixel(i % shown.Width, i / shown.Width) != shown.GetPixel(i % shown.Width, i / shown.Width)),
            "The native button must paint a visible keyboard cue");
    }

    internal static void SecondaryPanels(string dir, string? captures)
    {
        VisualCatalog.Loading.GetAwaiter().GetResult();
        foreach (var theme in new ThemeCatalog(dir).Available())
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        {
            var style = StudioStyle.From(theme);
            using var anchorForm = new Form { ClientSize = new Size(460, 45), AutoScaleMode = AutoScaleMode.None,
                StartPosition = FormStartPosition.Manual, Location = new Point(60, 60), ShowInTaskbar = false,
                BackColor = style.Background };
            var anchor = new Button { Text = "Panel", ForeColor = style.Text, BackColor = style.Surface };
            anchorForm.Controls.Add(anchor);
            anchorForm.Show();
            var audio = new TestAudio { Current = new("a", "Salida de audio con un nombre de dispositivo suficientemente largo para envolver el texto", 47, false) };
            var wifi = new FakeWifi();
            var adapters = new FakeAdapters();
            using var session = new ConnectionSession(_ => adapters, signal => { wifi.Notify = signal; return wifi; });
            using var audioPanel = new AudioPanel(anchor, false, style.Background, style.Text, style.Surface,
                signal => { audio.Notify = signal; return audio; });
            using var networkPanel = new ConnectionsPanel(anchor, false, session,
                _ => throw new Exception("Presentation tests must not open Windows Settings"));
            using var font = new Font(StudioStyle.BodyFont.FontFamily, StudioStyle.BodyFont.Size * dpi / 96f);
            foreach (var panel in new Form[] { audioPanel, networkPanel })
            {
                panel.AutoScaleMode = AutoScaleMode.None;
                panel.Scale(new SizeF(dpi / 96f, dpi / 96f));
                panel.Font = font;
                panel.Show(anchorForm);
            }
            var slider = Descendants(audioPanel).OfType<TrackBar>().Single();
            var mute = Descendants(audioPanel).OfType<Button>().Single();
            var status = Descendants(audioPanel).OfType<Label>().Single(l => l.AccessibleName == "Estado del audio");
            var feedback = Descendants(networkPanel).OfType<Label>().Single(l => l.AccessibleName == "Estado de la operación");
            var list = Descendants(networkPanel).OfType<ListBox>().Single();
            WaitForSearch(() => slider.Enabled && list.Items.Count == 2);
            Check(slider.Value == 47 && mute.Enabled && list.SelectedIndex == -1,
                "Initial presentation must preserve the endpoint and avoid selecting a network implicitly");
            var device = Descendants(audioPanel).OfType<Label>().Single(l => l.AccessibleName == "Dispositivo de salida");
            Check(!device.AutoEllipsis && device.Height > device.Font.Height,
                "Long device names must wrap instead of disappearing behind an ellipsis");
            audio.Current = AudioState.Unavailable("Windows no pudo leer el dispositivo de salida. Este mensaje largo debe quedar completo y permitir volver a consultar la salida predeterminada.");
            audio.Notify();
            wifi.State = new([Disconnected with { Networks = [], Denied = true,
                Error = "Windows restringe los detalles de este adaptador. El mensaje debe mostrarse completo incluso cuando aumenta el tamaño de fuente." }]);
            wifi.Notify(new(WifiEventKind.Changed));
            WaitForSearch(() => !slider.Enabled && !mute.Enabled && feedback.Text.Contains("restringe"));
            Check(status.AccessibleRole == AccessibleRole.Alert && feedback.AccessibleRole == AccessibleRole.Alert &&
                status.AccessibleDescription == status.Text && feedback.AccessibleDescription == feedback.Text,
                "Errors and restricted availability must expose the full accessible message");
            foreach (var panel in new Form[] { audioPanel, networkPanel })
            {
                panel.PerformLayout();
                var body = (TableLayoutPanel)panel.Controls.Cast<Control>().Single(c => c.Name == "panel-body");
                body.PerformLayout();
                var rows = body.Controls.Cast<Control>().Where(c => c.Visible).ToArray();
                foreach (var first in rows)
                foreach (var second in rows.Where(c => body.GetRow(c) > body.GetRow(first)))
                    Check(!first.Bounds.IntersectsWith(second.Bounds),
                        $"Panel rows overlap: {panel.Text}, {theme.Id}, {dpi} DPI, {first.GetType().Name} {first.Bounds}, {second.GetType().Name} {second.Bounds}");
                Check(body.AutoScroll && panel.BackColor == style.Background && panel.ForeColor == style.Text,
                    "Both panels must share themed surfaces and keep overflowing content reachable");
                var header = Descendants(panel).OfType<FlowLayoutPanel>().Single(c => c.Name == "panel-heading");
                Check(header.Controls.OfType<Label>().Single().Text == panel.Text &&
                    header.Controls.OfType<PanelArtwork>().Single().AccessibleRole == AccessibleRole.Graphic,
                    "Both panels must use a named heading and integrated artwork");
                Check(Descendants(panel).OfType<PanelDivider>().Count() == 2 &&
                    Descendants(panel).OfType<PanelDivider>().All(c => !c.TabStop),
                    "Panel separators must not enter the tab sequence");
                foreach (var line in Descendants(panel).OfType<Label>().Where(l => l.AutoSize && l.MaximumSize.Width > 0 && l.Text.Length > 0))
                {
                    var preferred = line.GetPreferredSize(new Size(line.Width, 0));
                    Check(!line.AutoEllipsis && line.Height >= preferred.Height &&
                        line.Right <= body.DisplayRectangle.Right,
                        $"Wrapped panel text is clipped: {panel.Text}, {theme.Id}, {dpi} DPI, {line.Bounds}, preferred={preferred}, display={body.DisplayRectangle}");
                }
                foreach (var button in Descendants(panel).OfType<Button>())
                    Check(button.FlatStyle == (style.HighContrast ? FlatStyle.Standard : FlatStyle.Flat) &&
                        button.BackColor == style.Surface && button.ForeColor == style.Text,
                        "Panel actions must share styling without replacing native controls");
                using var picture = CapturePanel(panel);
                if (captures != null)
                {
                    Directory.CreateDirectory(captures);
                    picture.Save(Path.Combine(captures, $"panel-{panel.Text}-{theme.Id}-{dpi}-error.png"),
                        System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            wifi.State = new([Disconnected with { Networks = [] }]);
            wifi.Notify(new(WifiEventKind.Changed));
            audio.Current = new("b", "Salida B", 35, true);
            audio.Notify();
            WaitForSearch(() => slider.Enabled && mute.Text == "Activar sonido" && feedback.Text.Contains("Sin redes disponibles"));
            Check(status.AccessibleRole == AccessibleRole.StaticText && feedback.AccessibleRole == AccessibleRole.StaticText,
                "Recovering availability must clear stale alert semantics");
            foreach (var panel in new Form[] { audioPanel, networkPanel })
            {
                var body = panel.Controls.Cast<Control>().Single(c => c.Name == "panel-body");
                var lastAction = Descendants(panel).OfType<Button>().Last(b => b.Visible);
                if (dpi == 96)
                    Check(body.ClientRectangle.Contains(body.RectangleToClient(lastAction.RectangleToScreen(lastAction.ClientRectangle))),
                        $"Normal panel actions require scrolling at 100%: {panel.Text}");
                ((ScrollableControl)body).ScrollControlIntoView(lastAction.Parent!);
                var reachable = body.RectangleToClient(lastAction.RectangleToScreen(lastAction.ClientRectangle));
                Check(body.ClientRectangle.Contains(reachable), "Scrolling must expose the complete last action");
                ((ScrollableControl)body).AutoScrollPosition = Point.Empty;
                if (captures != null)
                {
                    using var ready = CapturePanel(panel);
                    ready.Save(Path.Combine(captures, $"panel-{panel.Text}-{theme.Id}-{dpi}-ready.png"),
                        System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            audioPanel.Activate();
            slider.Focus();
            Check(Key(slider, Keys.Tab) && mute.Focused && Key(mute, Keys.Shift | Keys.Tab) && slider.Focused,
                "Header and separators must preserve the audio tab order");
            mute.Focus();
            CheckNativePanelFocus(mute);
            if (dpi == 96)
            {
                wifi.State = new([Disconnected with { Link = WifiLink.Connected, CurrentSsid = "41", CurrentProfile = "other" }]);
                wifi.Notify(new(WifiEventKind.Changed));
                WaitForSearch(() => list.Items.Count == 2 && feedback.Text.Length == 0);
                list.SelectedIndex = 0;
                var join = Descendants(networkPanel).OfType<Button>().Single(b => b.Text.StartsWith("Cambiar"));
                WaitForSearch(() => join.Enabled);
                networkPanel.Activate();
                CheckSwitchDialog(join); // Cancel the simulated change; do not call Connect.
            }
            Check(audio.Writes == 0 && wifi.Writes == 0 && wifi.Scans == 0,
                "Presentation and availability updates must not issue audio or network writes/scans");
            var audioSession = audioPanel.Session!;
            audioPanel.Close();
            networkPanel.Close();
            Check(slider.IsDisposed && list.IsDisposed && status.IsDisposed && feedback.IsDisposed,
                "Closing panels must dispose all presentation controls");
            session.Dispose();
            Check(audioSession.Completion.Wait(4000) && session.Completion.Wait(4000) &&
                audio.Released && wifi.Released && adapters.Released,
                "Closing test panels must release simulated sessions");
            anchorForm.Close();
        }

        static Bitmap CapturePanel(Form panel)
        {
            var picture = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
            return picture;
        }
    }
}
