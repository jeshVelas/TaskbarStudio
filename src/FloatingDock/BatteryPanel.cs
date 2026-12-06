namespace FloatingDock;

internal sealed class BatteryPanel : Form
{
    private readonly Control anchor;
    private readonly bool vertical;
    private readonly PowerMonitor monitor;
    private readonly Label level, status, source, message;

    internal BatteryPanel(Control anchor, bool vertical, PowerMonitor monitor, PanelPresentation presentation)
    {
        this.anchor = anchor;
        this.vertical = vertical;
        this.monitor = monitor;
        Text = AccessibleName = "Batería y energía";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        ClientSize = new Size(300, 248);
        presentation.ApplySurface(this);
        PanelPresentation.Initialize(this);
        var body = presentation.Body(7);
        body.ColumnStyles.Add(new(SizeType.Percent, 100));
        body.Controls.Add(presentation.Header("Batería y energía"), 0, 0);
        body.Controls.Add(presentation.Separator(), 0, 1);
        level = presentation.Information("Carga de batería", 272);
        status = presentation.Information("Estado de batería", 272);
        source = presentation.Information("Fuente de alimentación", 272);
        message = presentation.Information("Disponibilidad de energía", 272);
        body.Controls.Add(level, 0, 2);
        body.Controls.Add(status, 0, 3);
        body.Controls.Add(source, 0, 4);
        body.Controls.Add(message, 0, 5);
        var close = new Button { Text = "Cerrar", AccessibleName = "Cerrar información de batería", AutoSize = true };
        close.Click += (_, _) => Close();
        body.Controls.Add(presentation.Actions(close), 0, 6);
        Controls.Add(body);
        AcceptButton = CancelButton = close;
        monitor.Changed += Render;
        Shown += (_, _) => { Place(); close.Focus(); };
        Render();
    }

    private void Render()
    {
        if (IsDisposed || Disposing) return;
        var state = monitor.State;
        PanelPresentation.SetMessage(level, state.Presence == BatteryPresence.Absent ? "Sin batería" : state.Level);
        PanelPresentation.SetMessage(status, state.Status);
        PanelPresentation.SetMessage(source, state.Source);
        string? availability = state.Error ?? (state.Presence == BatteryPresence.Unknown
            ? "No se puede confirmar la presencia de batería." : state.Low ? "Batería baja." : null);
        PanelPresentation.SetMessage(message, availability ?? "", error: state.Error != null);
    }

    internal void Place()
    {
        var rect = anchor.RectangleToScreen(anchor.ClientRectangle);
        var area = Screen.FromRectangle(rect).WorkingArea;
        MaximumSize = area.Size;
        var bar = anchor.FindForm()?.Bounds ?? rect;
        int gap = LogicalToDeviceUnits(3);
        var position = vertical ? new Point(bar.Right + gap, rect.Top) :
            new Point(rect.Right - Width, bar.Top - Height - gap >= area.Top ? bar.Top - Height - gap : bar.Bottom + gap);
        Location = DockPlacement.Constrain(area, Size, position);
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
        if (disposing) monitor.Changed -= Render;
        base.Dispose(disposing);
    }
}
