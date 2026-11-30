using AppBarSupport;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Phase1.Tests;

internal static class AppBarSupportTests
{
    internal static void Run()
    {
        Program.Check(Marshal.SizeOf<Win32AppBarPlatform.APPBARDATA>() == 48, "APPBARDATA x64 size");
        var fake = new FakePlatform();
        using (var appBar = new AppBarRegistration(fake, 42, AppBarEdge.Left, 72))
        {
            var monitor = new Rectangle(0, 0, 1920, 1080);
            Program.Check(appBar.Start(0x8053, monitor), "Floating -> AppBar transition");
            Program.Check(appBar.IsRegistered && appBar.ActualBounds == new Rectangle(0, 0, 72, 1080), "Negotiated geometry");
            Program.Check(appBar.Start(0x8053, monitor) && fake.RegisterCount == 1, "Repeated enable must be idempotent");
            Program.Check(appBar.Reposition(monitor) && fake.MoveCount == 2, "Geometry reconciliation");
            appBar.NotifyWindowPositionChanged();
            Program.Check(fake.PositionChangeCount == 3, "Shell position notifications after negotiated moves");
            Program.Check(appBar.Stop() && !appBar.IsRegistered && appBar.ActualBounds.IsEmpty, "AppBar -> Floating transition");
            Program.Check(fake.RemoveCount == 1 && appBar.Stop() && fake.RemoveCount == 1, "Single removal");
        }

        var rejected = new FakePlatform { AcceptRegistration = false };
        using (var bar = new AppBarRegistration(new FakePlatform { OccupiedLeft = 60 }, 48, AppBarEdge.Left, 90))
        {
            Program.Check(bar.Start(0x8053, new Rectangle(0, 0, 1920, 1080)) &&
                bar.ActualBounds == new Rectangle(60, 0, 90, 1080), "Another reservation consumed the AppBar thickness");
        }
        using (var appBar = new AppBarRegistration(rejected, 43, AppBarEdge.Left, 72))
            Program.Check(!appBar.Start(0x8053, new Rectangle(0, 0, 1920, 1080)) && !appBar.IsRegistered, "Rejected registration");

        var failedQuery = new FakePlatform { AcceptQuery = false };
        using (var appBar = new AppBarRegistration(failedQuery, 44, AppBarEdge.Left, 72))
            Program.Check(!appBar.Start(0x8053, new Rectangle(0, 0, 1920, 1080)) && !appBar.IsRegistered && failedQuery.RemoveCount == 1,
                "Failed negotiation is rolled back");

        var offscreen = new FakePlatform { PlaceOutsideMonitor = true };
        using (var appBar = new AppBarRegistration(offscreen, 46, AppBarEdge.Left, 72))
            Program.Check(!appBar.Start(0x8053, new Rectangle(0, 0, 1920, 1080)) && !appBar.IsRegistered && offscreen.RemoveCount == 1,
                "Out-of-monitor Shell geometry was not rejected and rolled back");

        var failedRemove = new FakePlatform { AcceptQuery = false, AcceptRemoval = false };
        var retry = new AppBarRegistration(failedRemove, 45, AppBarEdge.Left, 72);
        Program.Check(!retry.Start(0x8053, new Rectangle(0, 0, 1920, 1080)) && retry.IsRegistered, "Failed rollback retains registration state");
        failedRemove.AcceptRemoval = true;
        Program.Check(retry.Stop() && !retry.IsRegistered && failedRemove.RemoveCount == 2, "Removal retry succeeds");
        retry.Dispose();
    }

    private sealed class FakePlatform : IAppBarPlatform
    {
        public bool AcceptRegistration = true, AcceptQuery = true, AcceptRemoval = true, PlaceOutsideMonitor;
        public int OccupiedLeft;
        public int RegisterCount, RemoveCount, MoveCount, PositionChangeCount;
        public bool Register(nint hwnd, uint callbackMessage) { RegisterCount++; return AcceptRegistration; }
        public bool Query(nint hwnd, AppBarEdge edge, ref Rectangle rectangle)
        {
            if (PlaceOutsideMonitor) rectangle.Offset(-100, 0);
            if (OccupiedLeft > 0) rectangle = Rectangle.FromLTRB(Math.Max(rectangle.Left, OccupiedLeft),
                rectangle.Top, rectangle.Right, rectangle.Bottom);
            return AcceptQuery;
        }
        public bool SetPosition(nint hwnd, AppBarEdge edge, ref Rectangle rectangle) => true;
        public bool Move(nint hwnd, Rectangle rectangle) { MoveCount++; return true; }
        public bool Remove(nint hwnd) { RemoveCount++; return AcceptRemoval; }
        public void PositionChanged(nint hwnd) => PositionChangeCount++;
    }
}
