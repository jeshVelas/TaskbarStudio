using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using FloatingDock;
using Personalization;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    [DllImport("gdi32.dll")] private static extern nint CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint value);
    [DllImport("gdi32.dll")] private static extern int CombineRgn(nint dest, nint first, nint second, int mode);
    [DllImport("gdi32.dll")] private static extern int OffsetRgn(nint region, int x, int y);
    [DllImport("gdi32.dll")] private static extern bool EqualRgn(nint first, nint second);
    [DllImport("gdi32.dll")] private static extern int GetRgnBox(nint region, out NativeRegionBounds bounds);
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRegionBounds
    {
        public int Left, Top, Right, Bottom;
        public override string ToString() => $"{Left},{Top}-{Right},{Bottom}";
    }
    [DllImport("gdi32.dll")] private static extern bool PtInRegion(nint region, int x, int y);
    [DllImport("user32.dll")] private static extern int GetWindowRgn(nint window, nint region);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);

    private static DockForm TransparencyDock(string dir, DockPositionModeTests.FakeAppBarPlatform? platform = null) =>
        CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: platform ?? new DockPositionModeTests.FakeAppBarPlatform(),
            connectAudio: signal => new TestAudio { Notify = signal });

    private static DockCapsule[] Capsules(DockForm dock) =>
        Descendants(dock).OfType<DockCapsule>().OrderBy(c => c.TabIndex).ToArray();

    // Read back HRGNs from Windows, rather than just asserting the managed Region property.
    private static void CheckCapsuleRegion(DockForm dock, bool vertical)
    {
        var capsules = Capsules(dock);
        Program.Check(capsules.Length == 3, "Three capsules must remain in the original window");
        nint actual = CreateRectRgn(0, 0, 0, 0), expected = CreateRectRgn(0, 0, 0, 0);
        nint child = CreateRectRgn(0, 0, 0, 0);
        try
        {
            Program.Check(GetWindowRgn(dock.Handle, actual) == 3, "Dock must have a disjoint native region");
            foreach (var capsule in capsules.Where(c => c.Visible))
            {
                Program.Check(GetWindowRgn(capsule.Handle, child) != 0, "Missing native capsule contour");
                Point origin = dock.PointToClient(capsule.PointToScreen(Point.Empty));
                Program.Check(OffsetRgn(child, origin.X, origin.Y) != 0 &&
                    CombineRgn(expected, expected, child, 2) != 0, "Cannot assemble expected capsule region");
                Program.Check(PtInRegion(actual, origin.X + capsule.Width / 2, origin.Y + capsule.Height / 2),
                    "Opaque capsule center was removed");
                Program.Check(!PtInRegion(actual, origin.X, origin.Y), "Rounded outer corner is opaque");
            }
            if (!EqualRgn(actual, expected))
            {
                var differences = new List<Point>();
                for (int y = 0; y < dock.Height && differences.Count < 8; y++)
                    for (int x = 0; x < dock.Width && differences.Count < 8; x++)
                        if (PtInRegion(actual, x, y) != PtInRegion(expected, x, y)) differences.Add(new(x, y));
                GetRgnBox(actual, out var actualBox);
                GetRgnBox(expected, out var expectedBox);
                throw new Exception($"Parent/child native contours differ at {string.Join(", ", differences)}; actual {actualBox}, expected {expectedBox}; DPI {dock.DeviceDpi}; " +
                    string.Join("; ", capsules.Select(c =>
                    {
                        GetWindowRgn(c.Handle, child);
                        GetRgnBox(child, out var box);
                        using var g = c.CreateGraphics();
                        return $"{c.Name}: {c.Bounds}, radius {c.CapsuleCornerRadius}, native {box}, managed {c.Region!.GetBounds(g)}";
                    })));
            }
            Program.Check(!PtInRegion(actual, 0, 0), "Outer padding intercepts mouse input");
            foreach (Point gap in CapsuleGaps(dock, vertical))
                Program.Check(!PtInRegion(actual, gap.X, gap.Y), "A capsule gap remains in the native region");
            foreach (var button in Descendants(dock).OfType<BarButton>().Where(c => c.Visible))
            {
                var center = dock.PointToClient(button.PointToScreen(new Point(button.Width / 2, button.Height / 2)));
                // AppBar's scrollable application zone may contain offscreen buttons.
                if (button.Parent!.ClientRectangle.Contains(button.Location))
                    Program.Check(PtInRegion(actual, center.X, center.Y), $"Visible control {button.Name} lost its hit surface");
            }
            Program.Check(dock.Opacity == 1 && dock.TransparencyKey == Color.Empty,
                "Icons and capsule surfaces must remain fully opaque without a color key");
        }
        finally { DeleteObject(child); DeleteObject(expected); DeleteObject(actual); }
    }

    private static Point[] CapsuleGaps(DockForm dock, bool vertical)
    {
        var bounds = Capsules(dock).Where(c => c.Visible)
            .Select(c => dock.RectangleToClient(c.RectangleToScreen(c.ClientRectangle)))
            .OrderBy(b => vertical ? b.Top : b.Left).ToArray();
        Program.Check(bounds.Length == 3, "Gap test requires three visible capsules");
        return Enumerable.Range(0, 2).Select(i => vertical
            ? new Point(bounds[i].Left + bounds[i].Width / 2, (bounds[i].Bottom + bounds[i + 1].Top) / 2)
            : new Point((bounds[i].Right + bounds[i + 1].Left) / 2, bounds[i].Top + bounds[i].Height / 2)).ToArray();
    }

    internal static void CapsuleTransparency(string dir)
    {
        string desktop = DesktopProbe.Snapshot();
        var platform = new DockPositionModeTests.FakeAppBarPlatform();
        using var dock = TransparencyDock(dir, platform);
        dock.Show();
        Application.DoEvents();
        foreach (string theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(dock, theme, true);
            foreach (bool vertical in new[] { false, true })
            {
                dock.SelectAppBarMode(vertical);
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    SetTestDpi(dock, dpi);
                    if (vertical)
                    {
                        dock.SelectAppBarMode(false);
                        dock.SelectAppBarMode(true);
                    }
                    Application.DoEvents();
                    CheckCapsuleRegion(dock, vertical);
                    if (vertical)
                    {
                        int notifications = platform.PositionChangedCount;
                        var capsule = Capsules(dock)[0];
                        capsule.ApplyCapsuleStyle(capsule.BackColor, capsule.CapsuleBorderColor,
                            capsule.CapsuleCornerRadius, dock.LogicalToDeviceUnits(1), capsule.Padding, capsule.Margin);
                        Program.Check(platform.PositionChangedCount == notifications,
                            "Updating a contour unnecessarily notified the Shell of an AppBar move");
                        CheckCapsuleRegion(dock, true);
                    }
                    var original = dock.Region;
                    var location = dock.Location;
                    if (!vertical) dock.Location = location + new Size(7, -7);
                    Program.Check(ReferenceEquals(original, dock.Region), "Moving the dock rebuilt its region");
                    CheckCapsuleRegion(dock, vertical);
                    dock.Location = location;
                }
                Console.WriteLine($"  {theme}, {(vertical ? "AppBar simulated" : "floating")}, 96/120/144/192 DPI: native region PASS");
            }
        }
        dock.SelectAppBarMode(false);
        SetTestDpi(dock, (int)DesktopProbe.GetDpiForWindow(dock.Handle));
        // A content-driven resize must update the region without any extra window/timer.
        Edit(dock, true, dialog => Descendants(dialog).OfType<CheckBox>().Single(c => c.Text == "Calculadora").Checked = false);
        CheckCapsuleRegion(dock, false);
        Edit(dock, true, dialog => Descendants(dialog).OfType<CheckBox>().Single(c => c.Text == "Calculadora").Checked = true);
        CheckCapsuleRegion(dock, false);
        dock.Hide();
        dock.Show();
        Application.DoEvents();
        CheckCapsuleRegion(dock, false);
        dock.Close();
        Program.Check(DesktopProbe.Snapshot() == desktop, "Simulated AppBar changed the real work area/taskbar");
    }

    internal static void CapsuleMouseTargets(string dir)
    {
        using var underlay = new Form { FormBorderStyle = FormBorderStyle.None, BackColor = Color.Magenta,
            StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen!.WorkingArea,
            ShowInTaskbar = false, TopMost = true };
        using var dock = TransparencyDock(dir);
        dock.TopMost = true;
        int clicksBehind = 0, gripClicks = 0;
        underlay.MouseDown += (_, _) => clicksBehind++;
        underlay.Show();
        dock.Show(underlay);
        Application.DoEvents();
        dock.Location = new Point(underlay.Left + 30, underlay.Top + 60);
        dock.BringToFront();
        Application.DoEvents();
        foreach (string theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(dock, theme, true);
            dock.Location = new Point(underlay.Left + 30, underlay.Top + 60);
            dock.BringToFront();
            underlay.Update();
            dock.Refresh();
            Application.DoEvents();
            foreach (Point gap in CapsuleGaps(dock, false).Append(Point.Empty))
            {
                Point screen = dock.PointToScreen(gap);
                nint target = WindowFromPoint(screen);
                if (GetAncestor(target, 2) != underlay.Handle && GetAncestor(target, 2) != dock.Handle)
                {
                    GetWindowThreadProcessId(target, out int processId);
                    throw new WindowIntegrationSmoke.DesktopUnavailable($"Another desktop window ({Process.GetProcessById(processId).ProcessName}) obscures the isolated mouse-target fixture at {screen}.");
                }
                Program.Check(target == underlay.Handle, "Windows still targets the dock in an empty gap");
                Point local = underlay.PointToClient(screen);
                nint packed = (local.Y << 16) | (local.X & 0xffff);
                // Synthetic delivery only to the HWND selected by Windows. No SendInput or cursor movement.
                SendMessageW(target, 0x0201, 1, packed);
                SendMessageW(target, 0x0202, 0, packed);
                using var pixel = new Bitmap(1, 1);
                using var graphics = Graphics.FromImage(pixel);
                try { graphics.CopyFromScreen(screen, Point.Empty, new Size(1, 1)); }
                catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode is 5 or 6)
                { throw new WindowIntegrationSmoke.DesktopUnavailable("Screen capture is unavailable on this desktop."); }
                Program.Check(pixel.GetPixel(0, 0).ToArgb() == underlay.BackColor.ToArgb(),
                    "Desktop compositing did not expose the test window in a gap");
            }
            foreach (var button in Descendants(dock).OfType<BarButton>().Where(c => c.Visible))
            {
                Point screen = button.PointToScreen(new Point(button.Width / 2, button.Height / 2));
                Program.Check(WindowFromPoint(screen) == button.Handle, $"Native mouse target lost for {button.Name}");
            }
        }
        var grip = Descendants(dock).Single(c => c.AccessibleName == "Mover barra");
        grip.MouseDown += (_, _) => gripClicks++;
        Point gripPoint = new(grip.Width / 2, grip.Height / 2);
        SendMessageW(grip.Handle, 0x0201, 1, (gripPoint.Y << 16) | gripPoint.X);
        Program.Check(grip.Capture, "Grip lost drag capture");
        SendMessageW(grip.Handle, 0x0202, 0, (gripPoint.Y << 16) | gripPoint.X);
        Program.Check(clicksBehind == 6 && gripClicks == 1 && !grip.Capture,
            "Gap delivery or capsule mouse capture/release regressed");
        dock.Close();
        underlay.Close();
    }

    internal static void CapsuleRegionLifetime(string dir)
    {
        using var dock = TransparencyDock(dir);
        dock.Show();
        Application.DoEvents();
        var layout = Descendants(dock).Single(c => c.Name == "dock-layout");
        var region = dock.Region;
        for (int i = 0; i < 100; i++) { layout.PerformLayout(); dock.Invalidate(); }
        Program.Check(ReferenceEquals(region, dock.Region), "Unchanged layout/paint allocates a new region");
        typeof(Control).GetMethod("RecreateHandle", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dock, null);
        Application.DoEvents();
        CheckCapsuleRegion(dock, false);
        var capsule = Capsules(dock).Single(c => c.Name == "application-zone");
        void ResizeContour(int i)
        {
            capsule.ApplyCapsuleStyle(capsule.BackColor, capsule.CapsuleBorderColor,
                (i % 2 == 0 ? 14 : 15), 1, capsule.Padding, capsule.Margin);
        }
        for (int i = 0; i < 20; i++) ResizeContour(i);
        var process = Process.GetCurrentProcess();
        uint before = DesktopProbe.GetGuiResources(process.Handle, 0);
        uint usersBefore = DesktopProbe.GetGuiResources(process.Handle, 1);
        for (int i = 0; i < 400; i++) ResizeContour(i);
        Application.DoEvents();
        uint after = DesktopProbe.GetGuiResources(process.Handle, 0);
        uint usersAfter = DesktopProbe.GetGuiResources(process.Handle, 1);
        Program.Check(after <= before + 2 && usersAfter <= usersBefore + 2,
            $"Region refresh leaks GDI/USER handles: {before}/{usersBefore} -> {after}/{usersAfter}");
        Console.WriteLine($"  400 contour updates: GDI {before}->{after}, USER {usersBefore}->{usersAfter}");
        CheckCapsuleRegion(dock, false);
        var disposedRegion = dock.Region;
        dock.Dispose();
        Program.Check(dock.Region == null && dock.IsDisposed && disposedRegion != null,
            "Dock disposal retained a managed region");
    }
}
