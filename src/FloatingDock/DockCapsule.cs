using System.Drawing.Drawing2D;

namespace FloatingDock;

internal sealed class DockCapsule : FlowLayoutPanel
{
    private int cornerRadius;
    private Color borderColor;
    private int borderWidth = 1;
    internal int CapsuleCornerRadius => cornerRadius;
    internal Color CapsuleBorderColor => borderColor;

    internal DockCapsule(string name)
    {
        Name = name;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        WrapContents = false;
        TabStop = false;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
    }

    internal void ApplyCapsuleStyle(Color fill, Color border, int radius, int width, Padding padding, Padding margin)
    {
        BackColor = fill;
        borderColor = border;
        cornerRadius = Math.Max(1, radius);
        borderWidth = Math.Max(1, width);
        Padding = padding;
        Margin = margin;
        UpdateRegion();
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateRegion();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ClientSize.Width <= 1 || ClientSize.Height <= 1) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedPath(new RectangleF(.5f, .5f, ClientSize.Width - 1f, ClientSize.Height - 1f), cornerRadius);
        using var pen = new Pen(borderColor, borderWidth);
        e.Graphics.DrawPath(pen, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Region?.Dispose();
            Region = null;
        }
        base.Dispose(disposing);
    }

    private void UpdateRegion()
    {
        if (ClientSize.Width <= 1 || ClientSize.Height <= 1) return;
        using var path = RoundedPath(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), cornerRadius);
        var next = new Region(path);
        var previous = Region;
        Region = next;
        previous?.Dispose();
    }

    private static GraphicsPath RoundedPath(RectangleF bounds, float radius)
    {
        float diameter = Math.Min(Math.Min(radius * 2, bounds.Width), bounds.Height);
        var path = new GraphicsPath();
        if (diameter <= 1)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
