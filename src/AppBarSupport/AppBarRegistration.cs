using System.Drawing;

namespace AppBarSupport;

public enum AppBarEdge : uint { Left = 0, Top = 1, Right = 2, Bottom = 3 }

public interface IAppBarPlatform
{
    bool Register(nint hwnd, uint callbackMessage);
    bool Query(nint hwnd, AppBarEdge edge, ref Rectangle rectangle);
    bool SetPosition(nint hwnd, AppBarEdge edge, ref Rectangle rectangle);
    bool Move(nint hwnd, Rectangle rectangle);
    bool Remove(nint hwnd);
    void PositionChanged(nint hwnd);
}

/// <summary>Reversible ABM_NEW/QUERYPOS/SETPOS/REMOVE protocol.</summary>
public sealed class AppBarRegistration : IDisposable
{
    private readonly IAppBarPlatform platform;
    private readonly nint hwnd;
    private readonly AppBarEdge edge;
    private bool registered;
    private bool disposed;
    private int currentThickness;
    public bool IsRegistered => registered;
    public Rectangle ActualBounds { get; private set; }

    public AppBarRegistration(IAppBarPlatform platform, nint hwnd, AppBarEdge edge, int thickness)
    {
        this.platform = platform;
        this.hwnd = hwnd;
        this.edge = edge;
        currentThickness = thickness;
    }

    public bool Start(uint callbackMessage, Rectangle monitorBounds)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (registered) return true;
        if (hwnd == 0 || currentThickness <= 0 || monitorBounds.Width <= 0 || monitorBounds.Height <= 0) return false;
        if (!platform.Register(hwnd, callbackMessage)) return false;
        registered = true;
        bool positioned;
        try { positioned = Negotiate(monitorBounds); }
        catch
        {
            if (platform.Remove(hwnd)) registered = false;
            throw;
        }
        if (positioned) return true;
        if (!platform.Remove(hwnd)) return false;
        registered = false;
        return false;
    }

    public bool Reposition(Rectangle monitorBounds) => registered && !disposed && Negotiate(monitorBounds);
    public void SetThickness(int value) { if (value > 0) currentThickness = value; }

    public void NotifyWindowPositionChanged()
    {
        if (registered && !disposed) platform.PositionChanged(hwnd);
    }

    private bool Negotiate(Rectangle monitor)
    {
        var available = monitor;
        if (!platform.Query(hwnd, edge, ref available) || available.Width <= 0 || available.Height <= 0 ||
            !monitor.Contains(available)) return false;
        // QUERYPOS subtracts other reservations. Anchor the requested thickness at the returned edge.
        int width = Math.Min(currentThickness, available.Width);
        int height = Math.Min(currentThickness, available.Height);
        var proposed = edge switch
        {
            AppBarEdge.Left => new Rectangle(available.Left, available.Top, width, available.Height),
            AppBarEdge.Right => new Rectangle(available.Right - width, available.Top, width, available.Height),
            AppBarEdge.Top => new Rectangle(available.Left, available.Top, available.Width, height),
            _ => new Rectangle(available.Left, available.Bottom - height, available.Width, height)
        };
        if (!platform.SetPosition(hwnd, edge, ref proposed) || proposed.Width <= 0 || proposed.Height <= 0 || !monitor.Contains(proposed)) return false;
        if (!platform.Move(hwnd, proposed)) return false;
        platform.PositionChanged(hwnd);
        ActualBounds = proposed;
        return true;
    }

    public bool Stop()
    {
        if (!registered) return true;
        if (!platform.Remove(hwnd)) return false;
        registered = false;
        ActualBounds = Rectangle.Empty;
        return true;
    }

    public void Dispose()
    {
        if (disposed) return;
        if (!Stop()) throw new InvalidOperationException("ABM_REMOVE failed; keep the window open and retry cleanup.");
        disposed = true;
    }
}
