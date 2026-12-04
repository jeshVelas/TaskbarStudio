namespace FloatingDock;

internal sealed class MinuteClock : IDisposable
{
    private readonly LocalClock source;
    private readonly System.Windows.Forms.Timer timer;
    private bool disposed;
    internal ClockFace Face { get; private set; }
    internal bool Running => timer.Enabled;
    internal event Action? Changed;

    internal MinuteClock(LocalClock source, System.Windows.Forms.Timer? timer = null)
    {
        this.source = source;
        this.timer = timer ?? new System.Windows.Forms.Timer();
        Face = source.Read().Face;
        this.timer.Tick += Tick;
    }

    private void Tick(object? sender, EventArgs e) => Synchronize();

    internal void Synchronize()
    {
        if (disposed) return;
        var (face, delay) = source.Read();
        // Restart even when the interval is equal: a broadcast can arrive between ticks.
        timer.Stop();
        timer.Interval = delay;
        timer.Start();
        if (Face == face) return;
        Face = face;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        timer.Stop();
        timer.Tick -= Tick;
        timer.Dispose();
        Changed = null;
    }
}

internal sealed partial class DockForm
{
    private readonly BarButton clockButton = new() { Name = "local-clock", AccessibleName = "Reloj y calendario",
        AccessibleRole = AccessibleRole.PushButton, UseMnemonic = false, TextImageRelation = TextImageRelation.ImageBeforeText };
    private readonly MinuteClock clock;
    private CalendarPopup? calendar;

    private void RenderClock()
    {
        var face = clock.Face;
        if (appBarRegistered)
        {
            clockButton.Text = string.Empty;
            clockButton.Height = 2 * clockButton.Font.Height + LogicalToDeviceUnits(8);
            clockButton.Invalidate();
        }
        else
        {
            int width = Math.Max(1, clockButton.Width - LogicalToDeviceUnits(8) - (clockButton.Image?.Width ?? 0));
            string Fit(string value) => TextRenderer.MeasureText(value, Font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width <= width ? value : Ellipsize(value, width, Font);
            string text = Fit(face.Time) + Environment.NewLine + Fit(face.ShortDate);
            if (clockButton.Text != text) clockButton.Text = text;
        }
        string description = $"{face.FullDate} · {face.Time} · Abrir calendario";
        if (clockButton.AccessibleDescription != description)
        {
            clockButton.SetActionDescription("Abrir calendario", description);
            toolTips.SetToolTip(clockButton, description);
        }
        calendar?.UpdateToday(face.Day);
    }

    // Paint at the final client size, after the Shell negotiation and WinForms layout.
    internal static void DrawAppBarClock(Graphics graphics, Rectangle bounds, Font font, Color ink, ClockFace face)
    {
        int inset = (int)Math.Ceiling(3 * graphics.DpiX / 96f);
        var inner = Rectangle.Inflate(bounds, -inset, -inset);
        if (inner.Width <= 0 || inner.Height < 2) return;
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags |= StringFormatFlags.NoWrap;
        using var brush = new SolidBrush(ink);
        float lineHeight = inner.Height / 2f;
        string time = Measure(face.Time).Width <= inner.Width ? face.Time : face.CompactTime;
        DrawLine(time, inner.Top);
        DrawLine(face.MonthDay, inner.Top + lineHeight);

        SizeF Measure(string value) => graphics.MeasureString(value, font, PointF.Empty, format);
        void DrawLine(string value, float top)
        {
            SizeF size = Measure(value);
            if (size.IsEmpty) return;
            float scale = Math.Min(1, Math.Min(inner.Width / size.Width, lineHeight / size.Height));
            var state = graphics.Save();
            try
            {
                graphics.TranslateTransform(inner.Left + (inner.Width - size.Width * scale) / 2,
                    top + (lineHeight - size.Height * scale) / 2);
                graphics.ScaleTransform(scale, scale);
                graphics.DrawString(value, font, brush, PointF.Empty, format);
            }
            finally { graphics.Restore(state); }
        }
    }

    private void ToggleCalendar()
    {
        CloseNetworkAndAudio();
        if (calendar != null) { calendar.Close(); return; }
        clock.Synchronize();
        calendar = new CalendarPopup(clock.Face.Day, BackColor, clockButton.BackColor, clockButton.ForeColor);
        calendar.FormClosed += (_, e) =>
        {
            calendar = null;
            if (e.CloseReason == CloseReason.UserClosing && !stopping && !Disposing) clockButton.Focus();
        };
        calendar.Place(clockButton, appBarRegistered);
        calendar.Show(this);
        calendar?.Place(clockButton, appBarRegistered);
    }
}
