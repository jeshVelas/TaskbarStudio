using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;

namespace FloatingDock;

internal static class BarAppearance
{
    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, in int value, int size);

    internal static void RequestRoundCorners(nint hwnd)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            const int windowCornerPreference = 33;
            int round = 2;
            // A compositor that declines the hint retains a fully usable rectangular window.
            _ = DwmSetWindowAttribute(hwnd, windowCornerPreference, in round, sizeof(int));
        }
    }

    internal static Color Mix(Color surface, Color ink, int percent)
    {
        int Channel(int a, int b) => (a * (100 - percent) + b * percent) / 100;
        return Color.FromArgb(Channel(surface.R, ink.R), Channel(surface.G, ink.G), Channel(surface.B, ink.B));
    }
}

internal sealed class BarButton : Button
{
    private GraphicsPath? outline;
    private GraphicsPath? corners;
    private SolidBrush? backdrop;
    private Pen? edge;
    private Size geometry;
    private int dpi;
    internal int OpenWindowCount { get; private set; }
    internal bool IsActiveWindow { get; private set; }
    private int minimizedCount;
    internal bool IsMinimizedWindow => OpenWindowCount > 0 && minimizedCount == OpenWindowCount;

    internal void ReplaceImage(Bitmap? image)
    {
        var previous = Image;
        Image = image;
        previous?.Dispose();
    }

    internal void SetActionDescription(string action, string description)
    {
        if (AccessibleDefaultActionDescription != action) AccessibleDefaultActionDescription = action;
        if (AccessibleDescription == description) return;
        AccessibleDescription = description;
        if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
    }

    internal void SetWindowState(int count, int minimized, bool active)
    {
        bool repaint = active != IsActiveWindow || Math.Min(2, OpenWindowCount) != Math.Min(2, count) ||
            (minimizedCount > 0) != (minimized > 0) || IsMinimizedWindow != (count > 0 && minimized == count);
        OpenWindowCount = count;
        IsActiveWindow = active;
        minimizedCount = minimized;
        if (repaint) Invalidate();
    }

    internal void SetOutline(Color background, Color border)
    {
        if (backdrop?.Color == background && edge?.Color == border) return;
        backdrop ??= new SolidBrush(background);
        edge ??= new Pen(border);
        backdrop.Color = background;
        edge.Color = border;
        Invalidate();
    }

    // Keep native Button input, labels, icons, hover, press and accessibility.
    // Only the tile edge is painted here. Paths change with size or monitor DPI.
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 4 || Height < 4) return;
        var smoothing = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (FlatStyle == FlatStyle.Flat && backdrop != null)
        {
            if (geometry != ClientSize || dpi != DeviceDpi)
            {
                geometry = ClientSize;
                dpi = DeviceDpi;
                outline?.Dispose();
                corners?.Dispose();
                outline = new GraphicsPath();
                var rect = new RectangleF(1, 1, Width - 2, Height - 2);
                float radius = Math.Min(LogicalToDeviceUnits(StudioStyle.CornerRadius), Math.Min(rect.Width, rect.Height) / 2);
                outline.AddRoundedRectangle(rect, new SizeF(radius, radius));
                corners = new GraphicsPath(FillMode.Alternate);
                corners.AddRectangle(ClientRectangle);
                corners.AddPath(outline, false);
            }
            e.Graphics.FillPath(backdrop, corners!);
            e.Graphics.DrawPath(edge!, outline!);
        }
        if (IsActiveWindow)
        {
            using var marker = new SolidBrush(ForeColor);
            int diameter = Math.Max(4, LogicalToDeviceUnits(6));
            e.Graphics.FillEllipse(marker, Width - diameter - LogicalToDeviceUnits(5),
                LogicalToDeviceUnits(5), diameter, diameter);
        }
        if (OpenWindowCount > 0)
        {
            using var marker = new SolidBrush(ForeColor);
            int side = Math.Max(2, LogicalToDeviceUnits(3));
            int x = LogicalToDeviceUnits(5);
            int y = Height - side - LogicalToDeviceUnits(3);
            e.Graphics.FillEllipse(marker, x, y, side, side);
            if (OpenWindowCount > 1) e.Graphics.FillEllipse(marker, x + side + 2, y, side, side);
        }
        if (minimizedCount > 0)
        {
            using var marker = new Pen(ForeColor, Math.Max(1, LogicalToDeviceUnits(2)));
            int right = Width - LogicalToDeviceUnits(6);
            int left = right - LogicalToDeviceUnits(12);
            int y = Height - LogicalToDeviceUnits(5);
            if (IsMinimizedWindow) e.Graphics.DrawLine(marker, left, y, right, y);
            else
            {
                int segment = LogicalToDeviceUnits(4);
                e.Graphics.DrawLine(marker, left, y, left + segment, y);
                e.Graphics.DrawLine(marker, right - segment, y, right, y);
            }
        }
        e.Graphics.SmoothingMode = smoothing;
        if (Focused)
        {
            var bounds = ClientRectangle;
            // Keep the bottom strip legible even on an empty pinned group.
            if (Tag is GroupBarItem) bounds.Height -= LogicalToDeviceUnits(7);
            KeyboardIndicator.Draw(e.Graphics, bounds, BackColor, DeviceDpi);
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ReplaceImage(null);
            outline?.Dispose();
            corners?.Dispose();
            backdrop?.Dispose();
            edge?.Dispose();
        }
        base.Dispose(disposing);
    }
}
