using System.Drawing.Drawing2D;

namespace FloatingDock;

internal static class KeyboardIndicator
{
    internal static int Scale(int dips, int dpi) => Math.Max(1, (dips * dpi + 48) / 96);

    internal static Rectangle FrameBounds(Rectangle bounds, int dpi)
    {
        int inset = Scale(2, dpi);
        return Rectangle.Inflate(bounds, -inset, -inset);
    }

    // Single renderer for keyboard cues. The path and stroke remain within local control bounds.
    internal static void Draw(Graphics graphics, Rectangle bounds, Color ink, int dpi, int cornerRadius)
    {
        const int strokeDips = 1;
        float stroke = Scale(strokeDips, dpi);
        int inset = Scale(2, dpi);
        var rect = new RectangleF(bounds.X + inset + stroke / 2, bounds.Y + inset + stroke / 2,
            bounds.Width - 2 * inset - stroke, bounds.Height - 2 * inset - stroke);
        if (rect.Width < stroke * 2 || rect.Height < stroke * 2) return;
        float radius = Math.Min(Scale(cornerRadius, dpi), Math.Min(rect.Width, rect.Height) / 2);
        var oldSmoothing = graphics.SmoothingMode;
        try
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = RoundedPath(rect, radius);
            using var pen = new Pen(ink, stroke);
            graphics.DrawPath(pen, path);
        }
        finally { graphics.SmoothingMode = oldSmoothing; }
    }

    internal static void DrawForSurface(Graphics graphics, Rectangle bounds, Color surface, int dpi) =>
        Draw(graphics, bounds, FocusInk(surface), dpi, 5);

    internal static Color FocusInk(Color surface) => surface.GetBrightness() < .5f
        ? Color.FromArgb(147, 191, 239) : Color.FromArgb(31, 95, 157);

    private static GraphicsPath RoundedPath(RectangleF bounds, float radius)
    {
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        if (diameter <= 1) { path.AddRectangle(bounds); return path; }
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void Apply(Button button)
    {
        bool keyboardNavigation = false;
        button.KeyDown += (_, _) => { keyboardNavigation = true; button.Invalidate(); };
        button.MouseDown += (_, _) => { keyboardNavigation = false; button.Invalidate(); };
        button.Paint += (_, e) =>
        {
            if (button.Focused && keyboardNavigation)
                DrawForSurface(e.Graphics, button.ClientRectangle, button.BackColor, button.DeviceDpi);
        };
        button.GotFocus += (_, _) => button.Invalidate();
        button.LostFocus += (_, _) => button.Invalidate();
    }

    internal static void Row(DrawItemEventArgs e, string text, Control owner, bool marked)
    {
        e.DrawBackground();
        var bounds = Rectangle.Inflate(e.Bounds, -Scale(6, owner.DeviceDpi), 0);
        TextRenderer.DrawText(e.Graphics, text, e.Font, bounds, e.ForeColor, TextFormatFlags.NoPrefix |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (marked) DrawForSurface(e.Graphics, e.Bounds, e.BackColor, owner.DeviceDpi);
    }
}
