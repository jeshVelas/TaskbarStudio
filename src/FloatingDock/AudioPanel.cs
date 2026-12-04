namespace FloatingDock;

internal sealed class AudioPanel : Form
{
    private readonly Control anchor;
    private readonly bool vertical;
    private readonly Func<Action, IAudioEndpoint> connect;
    private readonly Label device = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
        AccessibleName = "Dispositivo de salida", UseMnemonic = false };
    private readonly TrackBar slider = new() { Name = "volume", Dock = DockStyle.Fill, Minimum = 0, Maximum = 100,
        SmallChange = 1, LargeChange = 5, TickStyle = TickStyle.None, AccessibleName = "Volumen maestro", Enabled = false };
    private readonly Label percent = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Text = "—" };
    private readonly Button mute = new() { Name = "mute", Text = "Silenciar", AutoSize = true, Enabled = false };
    private readonly Label status = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Text = "Consultando la salida de audio…",
        AccessibleName = "Estado del audio", TextAlign = ContentAlignment.MiddleLeft };
    private AudioSession? session;
    internal AudioSession? Session => session;
    internal event Action<bool?>? MuteDisplayed;
    private string? displayedId;
    private bool displayedMute;
    private int posted;

    internal AudioPanel(Control anchor, bool vertical, Color background, Color ink, Color surface, Func<Action, IAudioEndpoint> connect)
    {
        this.anchor = anchor;
        this.vertical = vertical;
        this.connect = connect;
        Text = AccessibleName = "Audio";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        BackColor = slider.BackColor = background;
        ForeColor = ink;
        mute.BackColor = surface;
        mute.ForeColor = ink;
        ClientSize = new Size(320, 154);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 3, RowCount = 4 };
        layout.ColumnStyles.Add(new(SizeType.Absolute, 32));
        layout.ColumnStyles.Add(new(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new(SizeType.Absolute, 56));
        layout.RowStyles.Add(new(SizeType.Percent, 28));
        layout.RowStyles.Add(new(SizeType.Percent, 26));
        layout.RowStyles.Add(new(SizeType.Percent, 27));
        layout.RowStyles.Add(new(SizeType.Percent, 19));
        var speaker = new Label { Dock = DockStyle.Fill, Text = "🔊", TextAlign = ContentAlignment.MiddleCenter,
            AccessibleName = "Salida de audio" };
        layout.Controls.Add(speaker, 0, 0);
        layout.Controls.Add(device, 1, 0);
        layout.SetColumnSpan(device, 2);
        layout.Controls.Add(slider, 0, 1);
        layout.SetColumnSpan(slider, 2);
        layout.Controls.Add(percent, 2, 1);
        layout.Controls.Add(mute, 0, 2);
        layout.SetColumnSpan(mute, 3);
        layout.Controls.Add(status, 0, 3);
        layout.SetColumnSpan(status, 3);
        Controls.Add(layout);
        slider.TabIndex = 0;
        mute.TabIndex = 1;
        // Scroll is user input. Assigning Value from a callback does not raise it.
        slider.Scroll += (_, _) =>
        {
            if (displayedId == null) return;
            percent.Text = $"{slider.Value} %";
            session?.Request(displayedId, percent: slider.Value);
        };
        mute.Click += (_, _) => { if (displayedId != null) session?.Request(displayedId, muted: !displayedMute); };
        Shown += (_, _) =>
        {
            Place();
            session = new AudioSession(connect);
            session.Changed += QueueRender;
            Render();
        };
    }

    internal void ResumeAudio() => session?.Resume();

    internal void Place()
    {
        var rect = anchor.RectangleToScreen(anchor.ClientRectangle);
        var area = Screen.FromRectangle(rect).WorkingArea;
        var bar = anchor.FindForm()?.Bounds ?? rect;
        int gap = LogicalToDeviceUnits(3);
        var position = vertical ? new Point(bar.Right + gap, rect.Top) :
            new Point(rect.Right - Width, bar.Top - Height - gap >= area.Top ? bar.Top - Height - gap : bar.Bottom + gap);
        Location = DockPlacement.Constrain(area, Size, position);
    }

    private void QueueRender()
    {
        if (Interlocked.Exchange(ref posted, 1) != 0) return;
        try { BeginInvoke(() => { Interlocked.Exchange(ref posted, 0); Render(); }); }
        catch (InvalidOperationException) { } // Handle already destroyed on close.
    }

    private void Render()
    {
        if (session == null || IsDisposed || Disposing) return;
        var snapshot = session.State;
        bool firstDevice = displayedId == null && snapshot.DeviceId != null;
        displayedId = snapshot.DeviceId;
        displayedMute = snapshot.Muted == true;
        bool ready = displayedId != null;
        device.Text = ready ? snapshot.DeviceName : "Salida de audio";
        device.AccessibleDescription = device.Text;
        slider.Enabled = snapshot.Percent.HasValue;
        mute.Enabled = snapshot.Muted.HasValue;
        slider.Value = snapshot.Percent ?? 0;
        percent.Text = slider.Enabled ? $"{snapshot.Percent} %" : "—";
        mute.Text = mute.AccessibleName = displayedMute ? "Activar sonido" : "Silenciar";
        status.Text = snapshot.Error ?? (displayedMute ? "Silenciado" : "");
        status.AccessibleDescription = status.Text;
        MuteDisplayed?.Invoke(snapshot.Muted);
        if (firstDevice && ContainsFocus) slider.Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        if (anchor.CanFocus) { anchor.FindForm()?.Activate(); anchor.Focus(); }
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && session != null)
        {
            session.Changed -= QueueRender;
            session.Dispose();
            session = null;
        }
        base.Dispose(disposing);
    }
}

internal sealed partial class DockForm
{
    private readonly Func<Action, IAudioEndpoint> connectAudio;
    private readonly BarButton audioButton = new() { Name = "audio", Text = "🔊", AccessibleName = "Audio",
        AccessibleRole = AccessibleRole.PushButton };
    private AudioPanel? audioPanel;
    private bool? displayedDockMute;

    private void SetAudioPresentation(bool? muted)
    {
        if (displayedDockMute == muted || stopping) return;
        displayedDockMute = muted;
        RefreshAudioArtwork();
    }

    private void RefreshAudioArtwork()
    {
        audioButton.ReplaceImage(VisualCatalog.Current?.Render(DockArtwork.Volume, ArtworkSize(audioButton),
            styleSheet.Artwork, displayedDockMute));
        audioButton.Text = audioButton.Image == null ? displayedDockMute switch { true => "🔇", false => "🔊", null => "♩" } : "";
        string description = displayedDockMute switch
        {
            true => "Salida silenciada · Abrir audio",
            false => "Sonido activado · Abrir audio",
            null => "Cambiar el volumen y el silencio de la salida predeterminada."
        };
        audioButton.SetActionDescription("Abrir audio", description);
        toolTips.SetToolTip(audioButton, description);
    }

    private void AddAudio()
    {
        audioButton.SetActionDescription("Abrir audio", "Cambiar el volumen y el silencio de la salida predeterminada.");
        toolTips.SetToolTip(audioButton, audioButton.AccessibleDescription);
        audioButton.Click += (_, _) =>
        {
            if (audioPanel != null) { audioPanel.Close(); return; }
            connectionsPanel?.Close();
            calendar?.Close();
            systemMenu.Close();
            settingsMenu.Close();
            foreach (var entry in groupEntries.Values) entry.Menu.Close();
            audioPanel = new AudioPanel(audioButton, appBarRegistered, BackColor, audioButton.ForeColor, audioButton.BackColor, connectAudio);
            audioPanel.MuteDisplayed += SetAudioPresentation;
            audioPanel.FormClosed += (_, _) => { audioPanel = null; SetAudioPresentation(null); };
            audioPanel.Place();
            audioPanel.Show(this);
        };
        LocationChanged += (_, _) => audioPanel?.Place();
        audioButton.LocationChanged += (_, _) => audioPanel?.Place();
        settingsMenu.Opening += (_, _) => CloseNetworkAndAudio();
        systemMenu.Opening += (_, _) => CloseNetworkAndAudio();
        row.Controls.Add(audioButton);
    }
}
