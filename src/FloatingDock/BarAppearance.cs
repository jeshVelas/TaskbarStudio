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

internal enum DockWindowVisualState { Closed, Open, Active, Minimized }

internal sealed class BarButton : Button
{
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmMouseMove = 0x0200;
    private const int WmLeftButtonDown = 0x0201;
    private const int WmRightButtonDown = 0x0204;
    private const int WmMiddleButtonDown = 0x0207;
    private const int WmXButtonDown = 0x020B;
    private GraphicsPath? outline;
    private GraphicsPath? corners;
    private SolidBrush? backdrop;
    private Pen? edge;
    private Size geometry;
    private int dpi;
    internal int OpenWindowCount { get; private set; }
    internal DockWindowVisualState WindowVisualState { get; private set; }
    internal bool IsActiveWindow => WindowVisualState == DockWindowVisualState.Active;
    internal Color OutlineColor => edge?.Color ?? BackColor;
    internal bool IsMinimizedWindow => WindowVisualState == DockWindowVisualState.Minimized;
    internal bool NativeFocusCueSuppressed => !ShowFocusCues;
    private Color activeIndicatorColor;
    private Color openIndicatorColor;
    private Color minimizedIndicatorColor;
    internal bool ShowsKeyboardFocus => ResolveKeyboardFocus(Focused,
        (FindForm() as DockForm)?.KeyboardNavigationMode == true);

    internal static bool ResolveKeyboardFocus(bool focused, bool keyboardNavigation) => focused && keyboardNavigation;

    // The dock paints its keyboard cue using modality state. ButtonBase's separate rectangle
    // would otherwise be superimposed on that cue and cannot represent mouse-vs-keyboard input.
    protected override bool ShowFocusCues => false;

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

    internal void SetWindowState(int count, int minimized, bool active, StudioStyle style)
    {
        int windows = Math.Max(0, count);
        int minimizedWindows = Math.Clamp(minimized, 0, windows);
        var next = ResolveWindowVisualState(windows, minimizedWindows, active);
        var nextActiveColor = style.ActiveIndicator;
        var nextOpenColor = style.OpenIndicator;
        var nextMinimizedColor = style.MinimizedIndicator;
        bool repaint = next != WindowVisualState || activeIndicatorColor != nextActiveColor ||
            openIndicatorColor != nextOpenColor || minimizedIndicatorColor != nextMinimizedColor;
        OpenWindowCount = windows;
        WindowVisualState = next;
        activeIndicatorColor = nextActiveColor;
        openIndicatorColor = nextOpenColor;
        minimizedIndicatorColor = nextMinimizedColor;
        if (repaint) Invalidate();
    }

    internal static DockWindowVisualState ResolveWindowVisualState(int count, int minimized, bool active)
    {
        if (count <= 0) return DockWindowVisualState.Closed;
        if (active && minimized < count) return DockWindowVisualState.Active;
        return minimized >= count ? DockWindowVisualState.Minimized : DockWindowVisualState.Open;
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
    // Draw one reserved window-state marker; keyboard focus remains an independent frame.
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
        if (WindowVisualState != DockWindowVisualState.Closed)
        {
            int center = Width / 2;
            int y = Height - LogicalToDeviceUnits(4);
            switch (WindowVisualState)
            {
                case DockWindowVisualState.Active:
                {
                    int width = LogicalToDeviceUnits(12);
                    int height = Math.Max(2, LogicalToDeviceUnits(2));
                    using var marker = new SolidBrush(activeIndicatorColor.IsEmpty ? ForeColor : activeIndicatorColor);
                    e.Graphics.FillRectangle(marker, center - width / 2, y - height / 2, width, height);
                    break;
                }
                case DockWindowVisualState.Open:
                {
                    int diameter = Math.Max(3, LogicalToDeviceUnits(4));
                    using var marker = new SolidBrush(openIndicatorColor.IsEmpty ? ForeColor : openIndicatorColor);
                    e.Graphics.FillEllipse(marker, center - diameter / 2, y - diameter / 2, diameter, diameter);
                    break;
                }
                case DockWindowVisualState.Minimized:
                {
                    int width = LogicalToDeviceUnits(8);
                    int height = Math.Max(1, LogicalToDeviceUnits(1));
                    using var marker = new SolidBrush(minimizedIndicatorColor.IsEmpty ? ForeColor : minimizedIndicatorColor);
                    e.Graphics.FillRectangle(marker, center - width / 2, y - height / 2, width, height);
                    break;
                }
            }
        }
        e.Graphics.SmoothingMode = smoothing;
        if (ShowsKeyboardFocus)
        {
            var bounds = ClientRectangle;
            // Keep the bottom strip legible even on an empty pinned group.
            if (Tag is GroupBarItem) bounds.Height -= LogicalToDeviceUnits(7);
            var ink = FindForm() is DockForm dock ? dock.FocusIndicatorColor : KeyboardIndicator.FocusInk(BackColor);
            KeyboardIndicator.Draw(e.Graphics, bounds, ink, DeviceDpi, StudioStyle.CornerRadius);
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg is WmKeyDown or WmSysKeyDown)
            (FindForm() as DockForm)?.SetKeyboardNavigationMode(true);
        else if (m.Msg is WmMouseMove or WmLeftButtonDown or WmRightButtonDown or WmMiddleButtonDown or WmXButtonDown)
            (FindForm() as DockForm)?.SetKeyboardNavigationMode(false);
        base.WndProc(ref m);
    }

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
