namespace FloatingDock;

internal static class KeyboardIndicator
{
    internal static int Scale(int dips, int dpi) => Math.Max(1, (dips * dpi + 48) / 96);

    internal static void Draw(Graphics graphics, Rectangle bounds, Color surface, int dpi)
    {
        // A second, inset frame distinguishes focus from the tile edge and hover fill.
        int inset = Scale(2, dpi);
        var rect = Rectangle.Inflate(bounds, -inset, -inset);
        if (rect.Width < 4 || rect.Height < 4) return;
        var ink = surface.GetBrightness() < 0.5f ? Color.White : Color.Black;
        using var pen = new Pen(ink, Scale(2, dpi)) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset };
        graphics.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
    }

    internal static void Apply(Button button)
    {
        button.Paint += (_, e) =>
        {
            if (button.Focused) Draw(e.Graphics, button.ClientRectangle, button.BackColor, button.DeviceDpi);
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
        if (marked) Draw(e.Graphics, e.Bounds, e.BackColor, owner.DeviceDpi);
    }
}
