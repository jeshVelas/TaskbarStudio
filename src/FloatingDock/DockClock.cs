namespace FloatingDock;

internal sealed class MinuteClock : IDisposable
{
    private readonly LocalClock source;
    private readonly System.Windows.Forms.Timer timer;
    private bool disposed;
    internal ClockFace Face { get; private set; }
    internal bool Running => timer.Enabled;
    internal event Action? Changed;
    internal event Action? Synchronized;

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
        Synchronized?.Invoke();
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
        Synchronized = null;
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
            clockButton.Text = string.Empty;
            clockButton.Invalidate();
        }
        string description = $"{face.FullDate} · {face.Time} · Abrir calendario";
        if (clockButton.AccessibleDescription != description)
        {
            clockButton.SetActionDescription("Abrir calendario", description);
            toolTips.SetToolTip(clockButton, description);
        }
        calendar?.UpdateToday(face.Day);
    }

    internal static void DrawFloatingClock(Graphics graphics, Rectangle bounds, Font font, Color ink,
        ClockFace face, int artworkWidth)
    {
        int scale = (int)Math.Round(graphics.DpiX / 96f * 1000);
        int Px(int value) => Math.Max(1, (int)Math.Round(value * scale / 1000d));
        int inset = Px(3);
        int lineHeight = (bounds.Height - inset * 2) / 2;
        int textLeft = bounds.Left + inset + artworkWidth + Px(5);
        var textArea = new Rectangle(textLeft, bounds.Top + inset,
            Math.Max(1, bounds.Right - inset - textLeft), lineHeight);
        if (lineHeight < 2 || textArea.Width < 1) return;
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter |
            TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(graphics, face.CompactTime, font, textArea, ink, flags);
        textArea.Y += lineHeight;
        TextRenderer.DrawText(graphics, face.MonthDay, font, textArea, ink, flags);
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
