using System.Drawing;
using AppBarSupport;
using FloatingDock;
using Personalization;

namespace Phase1.Tests;

internal static class DockPositionModeTests
{
    internal static void Run(string directory)
    {
        var platform = new FakeAppBarPlatform();
        var themes = new ThemeCatalog(directory);
        var profiles = new ProfileStore(directory);
        using (var dock = DockSmoke.CreateIsolatedDock(false, themes, profiles, items: [], appBarPlatform: platform))
        {
            dock.SelectAppBarMode(true);
            Program.Check(dock.IsAppBarRegistered && platform.RegisterCount == 1, "Floating -> AppBar");
            dock.SelectAppBarMode(true);
            Program.Check(platform.RegisterCount == 1, "Repeated enable registered a second AppBar");
            Program.Check(dock.AppBarStatus.Contains("registrada", StringComparison.OrdinalIgnoreCase), "AppBar status is not visible to UI");

            platform.AcceptRemoval = false;
            dock.SelectAppBarMode(false);
            Program.Check(dock.IsAppBarRegistered && platform.RemoveCount == 1, "Failed removal lost the retryable AppBar state");
            platform.AcceptRemoval = true;
            dock.SelectAppBarMode(false);
            Program.Check(!dock.IsAppBarRegistered && platform.RemoveCount == 2, "AppBar -> Floating retry");
        }

        // The mode is session-only: constructing a fresh dock never registers an AppBar.
        var restartPlatform = new FakeAppBarPlatform();
        using (var restarted = DockSmoke.CreateIsolatedDock(false, themes, profiles, items: [], appBarPlatform: restartPlatform))
            Program.Check(!restarted.IsAppBarRegistered && restartPlatform.RegisterCount == 0, "AppBar mode was restored automatically");

        var closePlatform = new FakeAppBarPlatform();
        var closing = DockSmoke.CreateIsolatedDock(false, themes, profiles, items: [], appBarPlatform: closePlatform);
        closing.SelectAppBarMode(true);
        closing.Close();
        closing.Dispose();
        Program.Check(closePlatform.RemoveCount == 1, "Closing while registered did not request removal exactly once");

        var retryPlatform = new FakeAppBarPlatform { AcceptRemoval = false };
        using var retained = DockSmoke.CreateIsolatedDock(false, themes, profiles, items: [], appBarPlatform: retryPlatform);
        retained.SelectAppBarMode(true);
        nint registeredHandle = retained.Handle;
        bool rejected = false;
        try { retained.Dispose(); }
        catch (InvalidOperationException) { rejected = true; }
        finally { retryPlatform.AcceptRemoval = true; }
        Program.Check(rejected && !retained.IsDisposed && retained.IsHandleCreated && retained.Handle == registeredHandle &&
            retained.IsAppBarRegistered, "Dispose destroyed an HWND still needed for ABM_REMOVE");
        retained.Dispose();
        Program.Check(retained.IsDisposed && !retained.IsAppBarRegistered && retryPlatform.RemoveCount == 2,
            "Dispose did not retry removal of the retained registration");
    }

    internal static void GraphicalSmoke(string directory)
    {
        string desktop = DesktopProbe.Snapshot();
        var themes = new ThemeCatalog(directory);
        var profiles = new ProfileStore(directory);
        var platform = new FakeAppBarPlatform();
        using (var dock = DockSmoke.CreateIsolatedDock(false, themes, profiles, items: [], appBarPlatform: platform))
        {
            dock.Show();
            Application.DoEvents();
            dock.SelectAppBarMode(true);
            Application.DoEvents();
            Program.Check(dock.IsAppBarRegistered && dock.DockFlowDirection == FlowDirection.TopDown && dock.Width == 72,
                "AppBar visual layout or negotiated bounds");
            var mode = dock.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == "Modo de barra");
            Program.Check(mode.DropDownItems.OfType<ToolStripMenuItem>().Single(item => item.Text?.StartsWith("AppBar experimental") == true).Checked,
                "AppBar mode not marked selected");
            dock.SelectAppBarMode(false);
            Application.DoEvents();
            Program.Check(!dock.IsAppBarRegistered && dock.DockFlowDirection == FlowDirection.LeftToRight && dock.Width != 72,
                "Floating visual layout was not restored");
            Program.Check(DesktopProbe.Snapshot() == desktop, "Simulated mode changed the real desktop work area");
            dock.Close();
            Application.DoEvents();
        }

        var closePlatform = new FakeAppBarPlatform();
        using (var dock = DockSmoke.CreateIsolatedDock(false, themes, profiles, items: [], appBarPlatform: closePlatform))
        {
            dock.Show();
            Application.DoEvents();
            dock.SelectAppBarMode(true);
            dock.Close();
            Application.DoEvents();
            Program.Check(!dock.IsAppBarRegistered && closePlatform.RemoveCount == 1, "Close did not remove registered AppBar");
        }
        Program.Check(DesktopProbe.Snapshot() == desktop, "Closing the simulated AppBar changed the real work area");
    }

    internal sealed class FakeAppBarPlatform : IAppBarPlatform
    {
        public bool AcceptRemoval = true;
        public bool AcceptRegistration = true;
        public int RegisterCount, RemoveCount, PositionChangedCount;
        public bool Register(nint hwnd, uint callbackMessage) { RegisterCount++; return AcceptRegistration; }
        public bool Query(nint hwnd, AppBarEdge edge, ref Rectangle rectangle)
        {
            rectangle = new Rectangle(0, 0, 72, Math.Max(400, rectangle.Height));
            return true;
        }
        public bool SetPosition(nint hwnd, AppBarEdge edge, ref Rectangle rectangle) => true;
        public bool Move(nint hwnd, Rectangle rectangle) => true;
        public bool Remove(nint hwnd) { RemoveCount++; return AcceptRemoval; }
        public void PositionChanged(nint hwnd) { PositionChangedCount++; }
    }
}
