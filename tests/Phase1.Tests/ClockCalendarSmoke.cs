using System.Globalization;
using FloatingDock;
using Personalization;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private sealed class TestMinuteTimer : System.Windows.Forms.Timer
    {
        internal void Fire() => OnTick(EventArgs.Empty);
    }

    internal static void ClockMinutes()
    {
        var now = new DateTime(2026, 11, 29, 23, 59, 59, 875);
        string locale = "en-US";
        int reads = 0, changes = 0;
        var source = new LocalClock(() => { reads++; return now; }, () => locale);
        var timer = new TestMinuteTimer();
        bool disposed = false;
        timer.Disposed += (_, _) => disposed = true;
        using var clock = new MinuteClock(source, timer);
        clock.Changed += () => changes++;
        clock.Synchronize();
        AssertFloatingClock(clock.Face, "en-US");
        Program.Check(clock.Running && timer.Interval == 125 && clock.Face.Time.StartsWith("11:59") &&
            clock.Face.Time.EndsWith("PM") && clock.Face.ShortDate == "11/29/2026", "US date, 12-hour clock or initial deadline");
        clock.Synchronize();
        Program.Check(changes == 0, "Duplicate minute published");
        now = now.Date.AddDays(1);
        timer.Fire();
        AssertFloatingClock(clock.Face, "midnight rollover");
        Program.Check(changes == 1 && timer.Interval == 60000 && clock.Face.Day == now.Date &&
            clock.Face.Time.StartsWith("12:00") && clock.Face.Time.EndsWith("AM"), "Midnight rollover");
        now = now.AddHours(17).AddMilliseconds(3210);
        locale = "en-GB";
        timer.Fire();
        AssertFloatingClock(clock.Face, "en-GB");
        Program.Check(changes == 2 && timer.Interval == 56790 && clock.Face.Time == "17:00" &&
            clock.Face.ShortDate == "30/11/2026", "Late tick drifted or retained US time/date");
        locale = "de-DE";
        now = now.AddHours(-2);
        timer.Fire();
        AssertFloatingClock(clock.Face, "de-DE");
        Program.Check(clock.Face.Time == "15:00" && clock.Face.ShortDate == "30.11.2026", "Missed broadcast recovery");
        clock.Dispose();
        int stoppedReads = reads;
        timer.Fire();
        clock.Synchronize();
        Program.Check(disposed && !timer.Enabled && reads == stoppedReads, "Disposed clock kept a timer subscription");
    }

    private static void AssertFloatingClock(ClockFace face, string scenario)
    {
        Color background = Color.FromArgb(24, 28, 34), ink = Color.FromArgb(220, 232, 248);
        using var bitmap = new Bitmap(96, 40);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(background);
        DockForm.DrawFloatingClock(graphics, new Rectangle(0, 0, bitmap.Width, bitmap.Height),
            SystemFonts.MessageBoxFont ?? Control.DefaultFont, ink, face, 18);
        bool HasInk(int top, int bottom)
        {
            for (int y = top; y < bottom; y++)
            for (int x = 28; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (Math.Abs(pixel.R - background.R) + Math.Abs(pixel.G - background.G) +
                    Math.Abs(pixel.B - background.B) > 30) return true;
            }
            return false;
        }
        Program.Check(HasInk(0, bitmap.Height / 2) && HasInk(bitmap.Height / 2, bitmap.Height),
            $"Floating clock time/date lines missing for {scenario}: {face}");
    }

    internal static void ClockCalendar(string dir)
    {
        var utc = new DateTimeOffset(2026, 11, 29, 1, 9, 21, TimeSpan.Zero);
        var offset = TimeSpan.Zero;
        string locale = "en-GB";
        var clock = new LocalClock(() => utc.ToOffset(offset).DateTime, () => locale);
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(), clockSource: clock);
        dock.Show();
        dock.Activate();
        Application.DoEvents();
        var tile = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "local-clock");
        var search = Descendants(dock).OfType<Button>().Single(b => b.Name == "document-search");
        var accessible = tile.AccessibilityObject;
        Program.Check(accessible.Role == AccessibleRole.PushButton && accessible.Name == "Reloj y calendario" &&
            accessible.Description!.Contains(clock.Read().Face.FullDate) && accessible.DefaultAction == "Abrir calendario", "Clock accessibility");
        string initialDescription = tile.AccessibleDescription!;
        SendMessageW(dock.Handle, 0x001E, 0, 0);
        Program.Check(tile.AccessibleDescription == initialDescription, "Same minute reassigned accessible clock text");
        offset = TimeSpan.FromHours(-5);
        SendMessageW(dock.Handle, 0x001E, 0, 0);
        var changedZone = clock.Read().Face;
        Program.Check(tile.AccessibleDescription!.Contains(changedZone.Time) &&
            tile.AccessibleDescription.Contains(changedZone.FullDate), "Zone change across midnight");
        utc = utc.AddDays(4).AddMinutes(17);
        SendMessageW(dock.Handle, 0x0218, 18, 0);
        var resumed = clock.Read().Face;
        Program.Check(tile.AccessibleDescription!.Contains(resumed.Time) && tile.AccessibleDescription.Contains(resumed.FullDate),
            "Resume missed new date");
        utc = utc.AddHours(-3);
        SendMessageW(dock.Handle, 0x001E, 0, 0);
        var changedTime = clock.Read().Face;
        Program.Check(tile.AccessibleDescription!.Contains(changedTime.Time) &&
            tile.AccessibleDescription.Contains(changedTime.FullDate), "Manual wall-clock change");
        locale = "en-US";
        SendMessageW(dock.Handle, 0x001A, 0, 0);
        var changedFormat = clock.Read().Face;
        Program.Check(tile.AccessibleDescription!.Contains(changedFormat.Time) &&
            tile.AccessibleDescription.Contains(changedFormat.FullDate),
            "Format change");
        AssertFloatingClock(clock.Read().Face, "live en-US calendar date");
        search.Focus();
        Program.Check(Key(search, Keys.Shift | Keys.Tab) && tile.Focused && Key(tile, Keys.Tab) && search.Focused, "Clock tab order");
        tile.Focus();
        Key(tile, Keys.Space, dispatch: true);
        Application.DoEvents();
        var popup = dock.OwnedForms.OfType<CalendarPopup>().Single();
        var month = Descendants(popup).OfType<MonthCalendar>().Single();
        var today = Descendants(popup).OfType<Button>().Single();
        var day = clock.Read().Face.Day;
        Program.Check(month.Focused && month.TodayDate == day && month.SelectionStart == day &&
            month.AccessibilityObject.Name == "Calendario mensual" && Screen.FromControl(tile).WorkingArea.Contains(popup.Bounds),
            "Opening month, bounds, focus or today");
        Key(month, Keys.PageDown, dispatch: true);
        Program.Check(month.SelectionStart.Month == day.AddMonths(1).Month, "Next month");
        Key(month, Keys.PageUp, dispatch: true);
        Key(month, Keys.Right, dispatch: true);
        Program.Check(month.SelectionStart == day.AddDays(1) && clock.Read().Face.Day == day, "Previous month or independent selection");
        utc = utc.AddDays(2);
        SendMessageW(dock.Handle, 0x001E, 0, 0);
        Program.Check(month.TodayDate == day.AddDays(2) && month.SelectionStart == day.AddDays(1),
            "Today marker did not advance independently of the selected date");
        Key(month, Keys.Tab);
        Program.Check(today.Focused, "Today not reachable with Tab");
        Key(today, Keys.Space, dispatch: true);
        Program.Check(month.Focused && month.SelectionStart == clock.Read().Face.Day && month.TodayDate == month.SelectionStart, "Return to today");
        Program.Check(Key(month, Keys.Escape) && popup.IsDisposed && tile.Focused && dock.Visible, "Escape or return focus");
        var dark = tile.BackColor;
        Select(dock, "minimal-light", accept: true);
        Program.Check(SystemInformation.HighContrast || dark != tile.BackColor, "Clock theme");
        tile.Focus();
        Key(tile, Keys.Enter, dispatch: true);
        var floating = dock.OwnedForms.OfType<CalendarPopup>().Single();
        dock.SelectAppBarMode(true);
        Program.Check(floating.IsDisposed && dock.IsAppBarRegistered && dock.ClientSize.Width >= tile.Right, "AppBar transition");
        tile.PerformClick();
        var vertical = dock.OwnedForms.OfType<CalendarPopup>().Single();
        Program.Check(Screen.FromControl(tile).WorkingArea.Contains(vertical.Bounds) &&
            Descendants(vertical).OfType<MonthCalendar>().Single().BackColor == tile.BackColor, "Vertical popup bounds or theme");
        dock.SelectAppBarMode(false);
        Program.Check(vertical.IsDisposed, "Vertical popup survived floating transition");
        tile.PerformClick();
        var last = dock.OwnedForms.OfType<CalendarPopup>().Single();
        dock.Close();
        Program.Check(last.IsDisposed && tile.IsDisposed && dock.IsDisposed, "Orphan calendar or clock on shutdown");
    }

    internal static void LiveClock(string dir)
    {
        var before = DateTime.Now;
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir));
        dock.Show();
        var tile = Descendants(dock).OfType<Button>().Single(b => b.Name == "local-clock");
        tile.PerformClick();
        Application.DoEvents();
        var month = Descendants(dock.OwnedForms.OfType<CalendarPopup>().Single()).OfType<MonthCalendar>().Single();
        var after = DateTime.Now;
        string Normalize(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
        using var clockImage = Capture(tile);
        int textLeft = Math.Min(clockImage.Width - 1, (tile.Image?.Width ?? 0) + dock.LogicalToDeviceUnits(8));
        bool HasClockInk(int top, int bottom)
        {
            for (int y = top; y < bottom; y++)
            for (int x = textLeft; x < clockImage.Width; x++)
            {
                var pixel = clockImage.GetPixel(x, y);
                var background = tile.BackColor;
                if (Math.Abs(pixel.R - background.R) + Math.Abs(pixel.G - background.G) +
                    Math.Abs(pixel.B - background.B) > 48) return true;
            }
            return false;
        }
        string description = tile.AccessibleDescription ?? string.Empty;
        Program.Check(new[] { before, after }.Any(t => month.TodayDate == t.Date &&
            Normalize(description).Contains(Normalize(t.ToString("t", CultureInfo.CurrentCulture))) &&
            Normalize(description).Contains(Normalize(t.ToString("D", CultureInfo.CurrentCulture)))) &&
            HasClockInk(0, clockImage.Height / 2) && HasClockInk(clockImage.Height / 2, clockImage.Height),
            "Actual local time/date in dock and visible two-line clock");
        Console.WriteLine($"Local clock ({CultureInfo.CurrentCulture.Name}) {description}");
        dock.Close();
    }

    internal static void LiveAppBarClock(string dir)
    {
        string desktop = DesktopProbe.Snapshot();
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir));
        dock.Show();
        var tile = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "local-clock");
        var size = tile.Size;
        try
        {
            dock.SelectAppBarMode(true);
            Application.DoEvents();
            Console.WriteLine($"AppBar DPI={tile.DeviceDpi}, client={dock.ClientSize}, clock={tile.Size}");
            Program.Check(dock.IsAppBarRegistered && tile.Width >= dock.LogicalToDeviceUnits(42) &&
                tile.Height <= 2 * tile.Font.Height + tile.LogicalToDeviceUnits(10), "Clock bounds in negotiated AppBar");
            foreach (var button in Descendants(dock).OfType<Button>().Where(b => b.Visible))
                Program.Check(dock.Bounds.Contains(button.RectangleToScreen(button.ClientRectangle)), "Button outside AppBar: " + button.Name);
            CheckClockButtonPixels(tile);
            tile.PerformClick();
            var popup = dock.OwnedForms.OfType<CalendarPopup>().Single();
            Program.Check(Screen.FromControl(tile).WorkingArea.Contains(popup.Bounds), "Calendar outside work area");
            dock.SelectAppBarMode(false);
            Program.Check(popup.IsDisposed && tile.Size == size && tile.Text.Contains(Environment.NewLine), "Floating clock restoration");
        }
        finally { if (dock.IsAppBarRegistered) dock.SelectAppBarMode(false); dock.Close(); }
        Program.Check(DesktopProbe.Snapshot() == desktop, "Desktop not restored after clock test");
    }

    private static void CheckClockButtonPixels(BarButton button)
    {
        using var image = new Bitmap(button.Width, button.Height);
        button.DrawToBitmap(image, button.ClientRectangle);
        // Exclude the native border and rounded corners. Look for high-contrast glyphs inside each row.
        int inset = button.LogicalToDeviceUnits(5);
        foreach (int half in new[] { 0, 1 })
        {
            var points = new List<Point>();
            for (int y = half * image.Height / 2 + 1; y < (half + 1) * image.Height / 2 - 1; y++)
                for (int x = inset; x < image.Width - inset; x++)
                    if (Math.Abs(image.GetPixel(x, y).GetBrightness() - button.BackColor.GetBrightness()) > 0.35)
                        points.Add(new Point(x, y));
            Program.Check(points.Count > 0 && points.Max(p => p.X) - points.Min(p => p.X) > button.LogicalToDeviceUnits(15),
                "Clock button did not paint a full row");
        }
    }

    internal static void AppBarClockPixels(string dir)
    {
        var now = new DateTime(2026, 11, 30, 23, 58, 0);
        string locale = "en-US";
        var source = new LocalClock(() => now, () => locale);
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(), clockSource: source);
        dock.Show();
        dock.SelectAppBarMode(true);
        var tile = Descendants(dock).OfType<BarButton>().Single(b => b.Name == "local-clock");
        foreach (var theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(dock, theme, true);
            foreach (string regional in new[] { "en-US", "en-GB" })
            {
                locale = regional;
                SendMessageW(dock.Handle, 0x001A, 0, 0);
                var face = source.Read().Face;
                Program.Check(face.MonthDay == (locale == "en-US" ? "11/30" : "30/11") &&
                    face.CompactTime == (locale == "en-US" ? "11:58P" : "23:58") &&
                    tile.AccessibleDescription!.Contains(face.Time), "Localized compact forms or accessible time");
                CheckClockButtonPixels(tile);
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                    foreach (int logicalWidth in new[] { 62, 44 })
                        CheckClockRaster(tile, face, dpi, logicalWidth);
            }
        }
        dock.SelectAppBarMode(false);
        dock.Close();
    }

    private static void CheckClockRaster(BarButton tile, ClockFace face, int dpi, int logicalWidth)
    {
        // Scale the drawing surface and the font metrics without changing the desktop's DPI.
        int width = (int)Math.Round(logicalWidth * dpi / 96.0);
        int height = 2 * (int)Math.Ceiling(tile.Font.GetHeight(dpi)) + 8 * dpi / 96;
        using var bitmap = new Bitmap(width, height);
        bitmap.SetResolution(dpi, dpi);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(tile.BackColor);
        var bounds = new Rectangle(0, 0, width, height);
        DockForm.DrawAppBarClock(g, bounds, tile.Font, tile.ForeColor, face);
        using var format = StringFormat.GenericTypographic;
        int inset = (int)Math.Ceiling(3 * dpi / 96.0);
        bool fullFits = g.MeasureString(face.Time, tile.Font, PointF.Empty, format).Width <= width - 2 * inset;
        string expected = fullFits ? face.Time : face.CompactTime;
        using var reference = new Bitmap(width, height);
        reference.SetResolution(dpi, dpi);
        using var rg = Graphics.FromImage(reference);
        rg.Clear(tile.BackColor);
        DockForm.DrawAppBarClock(rg, bounds, tile.Font, tile.ForeColor, face with { Time = expected, CompactTime = expected });
        for (int half = 0; half < 2; half++)
        {
            var ink = Rectangle.Empty;
            for (int y = half * height / 2; y < (half + 1) * height / 2; y++)
                for (int x = 0; x < width; x++)
                {
                    int pixel = bitmap.GetPixel(x, y).ToArgb();
                    Program.Check(pixel == reference.GetPixel(x, y).ToArgb(), "Unexpected time representation");
                    if (pixel == tile.BackColor.ToArgb()) continue;
                    var point = new Rectangle(x, y, 1, 1);
                    ink = ink.IsEmpty ? point : Rectangle.Union(ink, point);
                }
            Program.Check(ink.Width > 15 * dpi / 96 && ink.Left > 0 && ink.Right < width &&
                Math.Abs(ink.Left - (width - ink.Right)) <= 4 * dpi / 96 &&
                ink.Top > half * height / 2 && ink.Bottom < (half + 1) * height / 2,
                $"Clipped, overlapped or off-center row {half} at {dpi} DPI: {ink} in {bounds}");
        }
    }
}
