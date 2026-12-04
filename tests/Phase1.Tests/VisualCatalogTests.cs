using FloatingDock;
using Personalization;
using System.Runtime.InteropServices;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    internal static void VisualResources(string dir)
    {
        var catalog = VisualCatalog.Loading.GetAwaiter().GetResult();
        var missing = VisualCatalog.Load(_ => null);
        var damaged = VisualCatalog.Load(_ => new MemoryStream([0, 1, 2]));
        foreach (var key in Enum.GetValues<DockArtwork>())
        {
            Check(missing.Render(key, 24, Color.White) == null && damaged.Render(key, 24, Color.White) == null, "Missing resource");
            foreach (Theme theme in new ThemeCatalog(dir).Available())
            {
                var style = StudioStyle.From(theme);
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    int size = KeyboardIndicator.Scale(theme.Layout.IconSize, dpi);
                    using var tile = catalog.Render(key, size, style.Artwork) ?? throw new Exception($"Missing embedded {key}");
                    Rectangle bounds = Rectangle.Empty;
                    int solid = 0;
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var pixel = tile.GetPixel(x, y);
                        if (pixel.A < 90) continue;
                        var point = new Rectangle(x, y, 1, 1);
                        bounds = bounds.IsEmpty ? point : Rectangle.Union(bounds, point);
                        if (pixel.A > 230 && Math.Abs(pixel.GetBrightness() - style.Surface.GetBrightness()) > 0.35) solid++;
                    }
                    Check(tile.Size == new Size(size, size) && tile.GetPixel(0, 0).A == 0 && solid > 0 &&
                        bounds.Left > 0 && bounds.Top > 0 && bounds.Right < size && bounds.Bottom < size, $"Clipped or illegible {key} at {dpi}");
                    // Normalized ink bounds in the original 256px PNGs (tolerance covers antialiasing).
                    (double w, double h) = key switch
                    {
                        DockArtwork.Search => (.74, .74), DockArtwork.Explorer => (.84, .67),
                        DockArtwork.Settings => (.82, .82), DockArtwork.Calendar => (.80, .77),
                        DockArtwork.Wifi => (.88, .67), _ => (.79, .66)
                    };
                    Check(Math.Abs(bounds.Width / (double)size - w) < .09 && Math.Abs(bounds.Height / (double)size - h) < .09,
                        $"Proportions changed for {key} at {dpi}");
                }
            }
        }
    }

    internal static void VisualSurface(string dir)
    {
        var platform = new DockPositionModeTests.FakeAppBarPlatform();
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir), appBarPlatform: platform);
        dock.Show();
        dock.Activate();
        var buttons = Descendants(dock).OfType<BarButton>().ToDictionary(b => b.Name);
        foreach (string theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(dock, theme, true);
            foreach (bool vertical in new[] { false, true })
            {
                dock.SelectAppBarMode(vertical);
                Application.DoEvents();
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    SetTestDpi(dock, dpi);
                    CheckLayout();
                }
                SetTestDpi(dock, (int)DesktopProbe.GetDpiForWindow(dock.Handle));
                Check((buttons["local-clock"].Image == null) == vertical, "Calendar and two-row clock");
                var search = buttons["document-search"];
                search.Focus();
                CheckFocusFrame(search);
                Check(Key(search, Keys.Shift | Keys.Tab) && buttons["local-clock"].Focused, "Calendar keyboard focus");
            }
            dock.SelectAppBarMode(false);
        }

        void CheckLayout()
        {
            foreach (var button in buttons.Values)
            {
                var rect = button.RectangleToScreen(button.ClientRectangle);
                Check(dock.Bounds.Contains(rect) && buttons.Values.All(other => button == other ||
                    !rect.IntersectsWith(other.RectangleToScreen(other.ClientRectangle))), $"Button layout: {button.Name} at {dock.DeviceDpi} DPI");
            }
            foreach (string id in new[] { "document-search", "system-settings", "explorer", "audio", "connections" })
            {
                var button = buttons[id];
                var image = button.Image!;
                Check(image.Width == image.Height && image.Width <= button.Width && image.Height < button.Height,
                    $"Artwork size: {id}, {image.Size} in {button.Size} at {dock.DeviceDpi} DPI");
                button.Invalidate();
                button.Update();
                Check(button.Image == image, $"Paint replaced {id}");
            }
            var settings = buttons["system-settings"];
            using var capture = Capture(settings);
            Rectangle ink = Rectangle.Empty;
            for (int y = 3; y < capture.Height - 3; y++)
            for (int x = 3; x < capture.Width - 3; x++)
            {
                if (Math.Abs(capture.GetPixel(x, y).GetBrightness() - settings.BackColor.GetBrightness()) < .4) continue;
                var pixel = new Rectangle(x, y, 1, 1);
                ink = ink.IsEmpty ? pixel : Rectangle.Union(ink, pixel);
            }
            Check(!ink.IsEmpty && Math.Abs(ink.Left + ink.Right - capture.Width) <= 4 &&
                Math.Abs(ink.Top + ink.Bottom - capture.Height) <= 4, $"Settings artwork off-center: {ink} in {capture.Size}");
        }
        var images = buttons.Values.Where(b => b.Image != null).Select(b => b.Image!).ToArray();
        dock.Close();
        foreach (var image in images)
        {
            try { _ = image.Width; throw new Exception("Control retained a live image after closing"); }
            catch (ArgumentException) { }
        }
    }

    // Deliver the DPI transition to our own HWND and let the normal theme/layout handler run.
    private static void SetTestDpi(DockForm dock, int dpi)
    {
        var bounds = dock.Bounds;
        var rect = GCHandle.Alloc(new[] { bounds.Left, bounds.Top, bounds.Right, bounds.Bottom }, GCHandleType.Pinned);
        try { SendMessageW(dock.Handle, 0x02E0, dpi | (dpi << 16), rect.AddrOfPinnedObject()); }
        finally { rect.Free(); }
        Application.DoEvents();
        Check(dock.DeviceDpi == dpi, $"Dock did not apply {dpi} DPI");
    }
}
