using FloatingDock;
using Personalization;
using ApplicationGrouping;
using System.Runtime.InteropServices;
using static Phase1.Tests.Program;
using WindowTracking;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    internal static void VisualResources(string dir, string? captureDirectory = null)
    {
        Check(BarButton.ResolveWindowVisualState(0, 0, false) == DockWindowVisualState.Closed &&
            BarButton.ResolveWindowVisualState(1, 0, false) == DockWindowVisualState.Open &&
            BarButton.ResolveWindowVisualState(1, 0, true) == DockWindowVisualState.Active &&
            BarButton.ResolveWindowVisualState(1, 1, false) == DockWindowVisualState.Minimized &&
            BarButton.ResolveWindowVisualState(1, 1, true) == DockWindowVisualState.Minimized &&
            BarButton.ResolveWindowVisualState(3, 2, false) == DockWindowVisualState.Open &&
            BarButton.ResolveWindowVisualState(3, 2, true) == DockWindowVisualState.Active &&
            BarButton.ResolveWindowVisualState(4, 4, false) == DockWindowVisualState.Minimized,
            "Closed/open/active/minimized precedence, including mixed groups");
        Check(!BarButton.ResolveKeyboardFocus(false, true) &&
            !BarButton.ResolveKeyboardFocus(true, false) &&
            BarButton.ResolveKeyboardFocus(true, true),
            "Keyboard focus frame requires real control focus and keyboard navigation modality");
        var catalog = VisualCatalog.Loading.GetAwaiter().GetResult();
        var localCatalogResources = typeof(VisualCatalog).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("FloatingDock.Artwork.Taskbar.", StringComparison.Ordinal) ||
                name.StartsWith("FloatingDock.Artwork.App.", StringComparison.Ordinal) ||
                name.StartsWith("FloatingDock.Artwork.Volume.", StringComparison.Ordinal))
            .ToArray();
        int taskbarResources = localCatalogResources.Count(name => name.StartsWith("FloatingDock.Artwork.Taskbar.", StringComparison.Ordinal));
        int appResources = localCatalogResources.Count(name => name.StartsWith("FloatingDock.Artwork.App.", StringComparison.Ordinal));
        int volumeResources = localCatalogResources.Count(name => name.StartsWith("FloatingDock.Artwork.Volume.", StringComparison.Ordinal));
        bool localFull = taskbarResources == 16 && appResources == 32 && volumeResources == 13;
        bool publicFallback = taskbarResources == 0 && appResources == 0 && volumeResources == 0;
        Check(localFull || publicFallback,
            $"Catalog must be complete LocalFull or explicit PublicFallback; got {taskbarResources}/{appResources}/{volumeResources}");
        Check(catalog.LoadedVolumeFrameCount == (localFull ? 5 : 0),
            localFull ? "All five selected volume-sequence frames must load" : "PublicFallback must not load pending volume frames");
        Check(catalog.LoadedArtworkCount == 6 && catalog.LoadedLauncherArtworkCount == (localFull ? 2 : 0),
            "Published taskbar artwork loads in both modes; pending launcher art loads only in LocalFull");
        foreach (DockIcon icon in Enum.GetValues<DockIcon>())
        {
            using var image = catalog.RenderLauncher(icon, 24, Color.LightSteelBlue);
            Check(icon == DockIcon.Explorer ? image?.Size == new Size(24, 24) :
                localFull ? image?.Size == new Size(24, 24) : image == null,
                $"Unexpected launcher artwork for {icon} in {(localFull ? "LocalFull" : "PublicFallback")}");
        }
        var brave = WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\Brave\brave.exe");
        var braveAppId = WindowTracking.ApplicationIdentity.FromAppId("Browser.Brave");
        var chrome = WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\Chrome\chrome.exe");
        var ambiguous = WindowTracking.ApplicationIdentity.FromAppId("Browser.Brave");
        WindowTracking.TrackedWindow[] AppWindows(WindowTracking.ApplicationIdentity? appIdentity, string? process,
            string title = "Application") =>
            [new(11, title, 101, process, false, false, 17, appIdentity) { Lifetime = 1 }];
        WindowTracking.TrackedWindow[] BraveWindow(string? process, string title = "Brave") => AppWindows(brave, process, title);
        using (var braveIcon = IconRenderer.RenderIdentifiedApplication(brave, BraveWindow("brave"), ThemeCatalog.Default, 24))
            Check(localFull ? braveIcon?.Size == new Size(24, 24) : braveIcon == null,
                "Brave executable identity resolves only when its pending integrated artwork is embedded");
        Check(catalog.LoadedLauncherArtworkCount == (localFull ? 3 : 0),
            "Application artwork is decoded on demand and only when the selected mode embeds it");
        Check(IconRenderer.RenderIdentifiedApplication(braveAppId, AppWindows(braveAppId, "brave"), ThemeCatalog.Default, 24) == null &&
            IconRenderer.RenderIdentifiedApplication(chrome, BraveWindow("chrome"), ThemeCatalog.Default, 24) == null &&
            IconRenderer.RenderIdentifiedApplication(ambiguous, BraveWindow("chrome", "Brave - Private Window"), ThemeCatalog.Default, 24) == null,
            "Do not assign Brave artwork from a different executable or an ambiguous app title/id");
        var observedBraveAppId = WindowTracking.ApplicationIdentity.FromAppId("Brave")!;
        Check(VisualCatalog.ResolveIdentifiedApplicationResource(observedBraveAppId,
                AppWindows(observedBraveAppId, "brave", "Unrelated document title")) == "13_brave" &&
            VisualCatalog.ResolveIdentifiedApplicationResource(observedBraveAppId,
                AppWindows(observedBraveAppId, "BRAVE")) == "13_brave",
            "Observed Brave AppUserModelId resolves with corroborating process metadata, independently of title");
        Check(VisualCatalog.ResolveIdentifiedApplicationResource(observedBraveAppId, []) == null &&
            VisualCatalog.ResolveIdentifiedApplicationResource(null, AppWindows(null, "brave")) == null &&
            new string?[] { null, "chrome", "msedge", "ApplicationFrameHost", "brave-helper" }.All(process =>
                VisualCatalog.ResolveIdentifiedApplicationResource(observedBraveAppId,
                    AppWindows(observedBraveAppId, process)) == null) &&
            VisualCatalog.ResolveIdentifiedApplicationResource(observedBraveAppId,
                AppWindows(observedBraveAppId, "brave").Append(AppWindows(observedBraveAppId, "chrome")[0])) == null &&
            VisualCatalog.ResolveIdentifiedApplicationResource(WindowTracking.ApplicationIdentity.FromAppId("Brave.Unverified"),
                AppWindows(observedBraveAppId, "brave")) == null,
            "Missing, unrecognized or mixed metadata must not receive the Brave catalog icon");
        var candidates = new (string Exe, string Asset)[]
        {
            ("brave.exe", "13_brave"), ("notepad.exe", "31_notas"), ("winword.exe", "01_word"), ("excel.exe", "02_excel"),
            ("powerpnt.exe", "03_powerpoint"), ("onenote.exe", "04_onenote"), ("outlook.exe", "05_outlook"),
            ("olk.exe", "05_outlook"), ("firefox.exe", "14_firefox"), ("whatsapp.exe", "15_whatsapp"),
            ("discord.exe", "16_discord"), ("telegram.exe", "17_telegram"), ("teams.exe", "18_teams"),
            ("ms-teams.exe", "18_teams"), ("zoom.exe", "19_zoom"), ("code.exe", "20_vscode"),
            ("windowsterminal.exe", "21_terminal"), ("githubdesktop.exe", "22_github"),
            ("spotify.exe", "24_spotify"), ("vlc.exe", "25_vlc")
        };
        foreach (var (exe, asset) in candidates)
        {
            string process = Path.GetFileNameWithoutExtension(exe);
            var identity = WindowTracking.ApplicationIdentity.FromExecutable($@"C:\Apps\{exe}");
            var windows = AppWindows(identity, process);
            Check(VisualCatalog.ResolveIdentifiedApplicationResource(identity, windows) == asset,
                $"Exact executable association was not resolved for {exe}");
            foreach (var theme in new[] { ThemeCatalog.Default, new ThemeCatalog(dir).Load("minimal-light") })
            foreach (int size in new[] { 24, 30, 36, 48 })
            {
                using var artwork = IconRenderer.RenderIdentifiedApplication(identity, windows, theme, size);
                if (!localFull)
                {
                    Check(artwork == null, "PublicFallback must not supply pending application artwork");
                    continue;
                }
                Check(artwork != null, $"Missing catalog artwork for {exe}");
                CheckArtworkTint(artwork!, StudioStyle.From(theme).Artwork, $"{exe}, {theme.Id}, {size}px");
            }
        }
        var braveAndChrome = BraveWindow("brave").Append(BraveWindow("chrome")[0]).ToArray();
        Check(VisualCatalog.ResolveIdentifiedApplicationResource(brave, braveAndChrome) == null &&
            VisualCatalog.ResolveIdentifiedApplicationResource(
                WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\unknown.exe"), AppWindows(
                    WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\unknown.exe"), "unknown")) == null &&
            (IconRenderer.RenderIdentifiedApplication(
                WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\winword.exe"), AppWindows(
                    WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\winword.exe"), "winword"),
                ThemeCatalog.Default, 24) is not null) == localFull &&
            IconRenderer.RenderIdentifiedApplication(
                WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\winword.exe"), AppWindows(
                    WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\unknown.exe"), "unknown"),
                ThemeCatalog.Default, 24) == null,
            "Mixed groups and unknown identities must fall back, while mapped embedded artwork resolves");
        static string Pixels(Bitmap bitmap) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Enumerable.Range(0, bitmap.Width * bitmap.Height).SelectMany(i => BitConverter.GetBytes(
                bitmap.GetPixel(i % bitmap.Width, i / bitmap.Width).ToArgb())).ToArray()));
        var braveIdentity = WindowTracking.ApplicationIdentity.FromExecutable(@"C:\Apps\Brave\brave.exe")!;
        foreach (var groupIdentity in new[] { braveIdentity, observedBraveAppId })
        foreach (var groupTheme in new[] { ThemeCatalog.Default, new ThemeCatalog(dir).Load("minimal-light") })
        using (var groups = new ApplicationGroups(LauncherItem.BuiltIns.OfType<IGroupLauncher>()))
        {
            var braveTrackedWindow = AppWindows(groupIdentity, "brave")[0];
            var profile = Profile.Default();
            groups.SetProfile(profile, groupTheme);
            groups.Reconcile(new(1, [braveTrackedWindow]));
            using var item = new GroupBarItem(groups.Groups.Single(group => group.Key.Application == groupIdentity), _ => { });
            var nativeIcon = new Bitmap(24, 24);
            using (var graphics = Graphics.FromImage(nativeIcon)) graphics.Clear(Color.OrangeRed);
            item.SetWindowIcon(nativeIcon);
            var renderer = new IconRenderer(new IconResources(dir));
            using var groupIcon = item.CreateIcon(renderer, profile, groupTheme, 24);
            using var resolvedIcon = IconRenderer.RenderIdentifiedApplication(groupIdentity, [braveTrackedWindow], groupTheme, 24);
            Check(groupIcon.Size == new Size(24, 24), "Brave group must retain a usable icon when integrated art is unavailable");
            var ink = StudioStyle.From(groupTheme).Artwork;
            bool hasExpectedTint = Enumerable.Range(0, groupIcon.Width).Any(x =>
                Enumerable.Range(0, groupIcon.Height).Any(y =>
                {
                    var pixel = groupIcon.GetPixel(x, y);
                    return pixel.A >= 192 && Math.Abs(pixel.R - ink.R) + Math.Abs(pixel.G - ink.G) +
                        Math.Abs(pixel.B - ink.B) < 24;
                }));
            bool hasBraveOrange = Enumerable.Range(0, groupIcon.Width).Any(x =>
                Enumerable.Range(0, groupIcon.Height).Any(y =>
                {
                    var pixel = groupIcon.GetPixel(x, y);
                    return pixel.A >= 128 && pixel.R > 100 && pixel.R > pixel.G * 1.25 && pixel.R > pixel.B * 1.25;
                }));
            if (localFull)
            {
                CheckArtworkTint(groupIcon, ink, $"Brave group, {groupIdentity.Kind}, {groupTheme.Id}");
                Check(resolvedIcon != null && Pixels(groupIcon) == Pixels(resolvedIcon) && hasExpectedTint && !hasBraveOrange,
                $"A Brave window group must use the exact-identity integrated artwork; identity={item.Group.Key.Application}; " +
                $"windowProcess={braveTrackedWindow.ProcessName}; hasMatch={IconRenderer.HasIdentifiedApplicationIcon(item.Group.Key.Application, item.Group.Windows)}; " +
                $"builtIn={item.Group.Icon.BuiltIn}; profile={item.Group.Icon.ProfileIcon}; theme={item.Group.Icon.ThemeIcon}; " +
                $"equal={resolvedIcon != null && Pixels(groupIcon) == Pixels(resolvedIcon)}; " +
                $"expectedTint={hasExpectedTint}; orange={hasBraveOrange}; catalog={VisualCatalog.Current != null}");
            }
            else
                Check(resolvedIcon == null && Pixels(groupIcon) == Pixels(nativeIcon),
                    "PublicFallback preserves the native icon when Brave artwork is not embedded");
            if (captureDirectory != null)
            {
                Directory.CreateDirectory(captureDirectory);
                using var preview = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
                    ClientSize = new Size(StudioStyle.CompactButtonWidth, StudioStyle.CompactButtonWidth),
                    BackColor = StudioStyle.From(groupTheme).Surface, StartPosition = FormStartPosition.Manual };
                var tile = new BarButton { Size = preview.ClientSize, AccessibleName = "Brave", Image = new Bitmap(groupIcon),
                    TextImageRelation = TextImageRelation.Overlay, ImageAlign = ContentAlignment.MiddleCenter };
                StudioStyle.From(groupTheme).Apply(tile, preview.BackColor, Padding.Empty);
                preview.Controls.Add(tile);
                preview.Show();
                Application.DoEvents();
                using var controlCapture = Capture(tile);
                controlCapture.Save(Path.Combine(captureDirectory, $"brave-{groupIdentity.Kind}-{groupTheme.Id}-control.png"),
                    System.Drawing.Imaging.ImageFormat.Png);
                preview.Close();
            }
        }
        static void CheckArtworkTint(Bitmap artwork, Color ink, string context)
        {
            var visible = Enumerable.Range(0, artwork.Width * artwork.Height)
                .Select(i => artwork.GetPixel(i % artwork.Width, i / artwork.Width)).Where(pixel => pixel.A >= 192).ToArray();
            var worst = visible.OrderByDescending(pixel => Math.Abs(pixel.R - ink.R) +
                Math.Abs(pixel.G - ink.G) + Math.Abs(pixel.B - ink.B)).FirstOrDefault();
            Check(visible.Length > 0 && visible.All(pixel =>
                Math.Abs(pixel.R - ink.R) + Math.Abs(pixel.G - ink.G) + Math.Abs(pixel.B - ink.B) < 24),
                $"Catalog artwork must use a single theme ink: {context}; expected={ink}; " +
                $"visible={visible.Length}; worst={worst}");
        }
        var volumeStates = new[] { (20, (bool?)false, true), (50, (bool?)false, true), (85, (bool?)false, true),
                (52, (bool?)true, true), ((int?)null, (bool?)null, true), (0, (bool?)false, true),
                ((int?)null, (bool?)null, false) }
            .Select(state => catalog.RenderVolume(32, Color.FromArgb(21, 32, 43), state.Item1, state.Item2, state.Item3)!)
            .ToArray();
        try
        {
            var visibleStates = volumeStates.Select(bitmap => bitmap.Size == new Size(32, 32) &&
                Enumerable.Range(0, bitmap.Height).Any(y => Enumerable.Range(0, bitmap.Width).Any(x => bitmap.GetPixel(x, y).A > 0))).ToArray();
            string[] statePixels = volumeStates.Select(Pixels).ToArray();
            int distinctStates = statePixels.Distinct().Count();
            bool stateContract = localFull
                ? distinctStates == volumeStates.Length
                : statePixels[0] == statePixels[1] && statePixels[1] == statePixels[2] &&
                    statePixels.Skip(3).Distinct().Count() == 4 && statePixels.Skip(3).All(state => state != statePixels[0]);
            Check(visibleStates.All(visible => visible) && stateContract,
                $"Volume state artwork visibility/distinction failed for {(localFull ? "LocalFull" : "PublicFallback")}: " +
                $"visible=[{string.Join(',', visibleStates)}], distinct={distinctStates}/{volumeStates.Length}, " +
                $"resource frames={catalog.LoadedVolumeFrameCount}");
            var level50 = volumeStates[1];
            using var level63 = catalog.RenderVolume(32, Color.FromArgb(21, 32, 43), 63, false)!;
            Check(Pixels(level50) == Pixels(level63), "63% volume should use the nearest static 50% sequence frame");
            Check(VisualCatalog.SelectVolumeFrame(0, false) is null &&
                VisualCatalog.SelectVolumeFrame(10, false) == VolumeFrame.Level10 &&
                VisualCatalog.SelectVolumeFrame(63, false) == VolumeFrame.Level50 &&
                VisualCatalog.SelectVolumeFrame(80, false) == VolumeFrame.Level80 &&
                VisualCatalog.SelectVolumeFrame(100, false) == VolumeFrame.Level100 &&
                VisualCatalog.SelectVolumeFrame(50, true) == VolumeFrame.Muted &&
                VisualCatalog.SelectVolumeFrame(null, null) is null &&
                VisualCatalog.SelectVolumeFrame(63, false, hasDevice: false) is null,
                "Volume frame mapping, zero, unknown or unavailable state");
        }
        finally { foreach (var bitmap in volumeStates) bitmap.Dispose(); }
        var fallbackVolumeCatalog = VisualCatalog.Load(name => name.StartsWith("Volume.", StringComparison.Ordinal)
            ? null : typeof(VisualCatalog).Assembly.GetManifestResourceStream($"FloatingDock.Artwork.{name}.png"));
        using var fallbackVolume = fallbackVolumeCatalog.RenderVolume(24, Color.CornflowerBlue, 63, false)
            ?? throw new Exception("Original speaker artwork was missing without sequence frames");
        Check(Enumerable.Range(0, fallbackVolume.Height).Any(y =>
            Enumerable.Range(0, fallbackVolume.Width).Any(x => fallbackVolume.GetPixel(x, y).A > 0)),
            "Original speaker artwork must remain visible when sequence frames are absent");
        var missing = VisualCatalog.Load(_ => null);
        var damaged = VisualCatalog.Load(_ => new MemoryStream([0, 1, 2]));
        foreach (var key in Enum.GetValues<DockArtwork>())
        {
            Check(missing.Render(key, 24, Color.White) == null && damaged.Render(key, 24, Color.White) == null, "Missing resource");
            foreach (Theme theme in new ThemeCatalog(dir).Available())
            {
                var style = StudioStyle.From(theme);
                Check(ContrastRatio(style.ActiveIndicator, style.Surface) >= 3 &&
                    ContrastRatio(style.OpenIndicator, style.Surface) >= 3 &&
                    ContrastRatio(style.MinimizedIndicator, style.Surface) >= 3 &&
                    ContrastRatio(style.FocusIndicator, style.Surface) >= 3,
                    $"Window-state marker contrast is too low for {theme.Id}");
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    int size = KeyboardIndicator.Scale(theme.Layout.IconSize, dpi);
                    using var tile = catalog.Render(key, size, style.Artwork) ?? throw new Exception($"Missing embedded {key}");
                    CheckArtworkTint(tile, style.Artwork, $"{key}, {theme.Id}, {dpi} DPI");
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
                        DockArtwork.Wifi => (.68, .56), _ => (.79, .66)
                    };
                    Check(!localFull || Math.Abs(bounds.Width / (double)size - w) < .09 && Math.Abs(bounds.Height / (double)size - h) < .09,
                        $"Proportions changed for {key} at {dpi}: bounds={bounds}, target={w:F2}x{h:F2}");
                }
            }
        }
        foreach (Theme theme in new ThemeCatalog(dir).Available())
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        {
            int size = KeyboardIndicator.Scale(24, dpi);
            using var volume = catalog.RenderVolume(size, StudioStyle.From(theme).Artwork, 63, false)!;
            Rectangle bounds = Rectangle.Empty;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (volume.GetPixel(x, y).A > 64)
                {
                    var pixel = new Rectangle(x, y, 1, 1);
                    bounds = bounds.IsEmpty ? pixel : Rectangle.Union(bounds, pixel);
                }
            Check(!bounds.IsEmpty && bounds.Width >= size * .60 && bounds.Height >= size * (localFull ? .65 : .60),
                $"Volume sequence frame was clipped or too thin for {theme.Id} at {dpi} DPI: {bounds}");
        }
    }

    private static double ContrastRatio(Color first, Color second)
    {
        static double Luminance(Color color)
        {
            static double Channel(byte value)
            {
                double normalized = value / 255d;
                return normalized <= .04045 ? normalized / 12.92 : Math.Pow((normalized + .055) / 1.055, 2.4);
            }
            return .2126 * Channel(color.R) + .7152 * Channel(color.G) + .0722 * Channel(color.B);
        }
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }

    internal static void VisualSurface(string dir, string? captureDirectory = null)
    {
        var platform = new DockPositionModeTests.FakeAppBarPlatform();
        var wifiProbe = new FakeWifi { State = new([Disconnected with { Link = WifiLink.Connected }]) };
        var adapterProbe = new FakeAdapters { State = new("desconectado", []) };
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir), appBarPlatform: platform,
            startConnections: () =>
            {
                var session = new ConnectionSession(_ => adapterProbe, signal => { wifiProbe.Notify = signal; return wifiProbe; });
                Check(SpinWait.SpinUntil(() => !session.View.Loading, 4000), "Wi-Fi presentation fixture did not initialize");
                return session;
            });
        dock.Show();
        dock.Activate();
        var observeConnections = typeof(DockForm).GetMethod("ObserveConnections",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?? throw new Exception("Dock connection observer was not found");
        _ = observeConnections.Invoke(dock, null);
        bool nextConnected = false;
        void UpdateWifi()
        {
            bool connected = nextConnected;
            nextConnected = !nextConnected;
            var expected = connected ? WifiLink.Connected : WifiLink.Disconnected;
            wifiProbe.State = new([Disconnected with { Link = expected }]);
            wifiProbe.Notify(new(WifiEventKind.Changed));
            WaitForSearch(() => dock.DisplayedLink == expected);
        }
        var buttons = Descendants(dock).OfType<BarButton>().Where(b => b.Visible).ToDictionary(b => b.Name);
        var searchZone = Descendants(dock).Single(c => c.Name == "search-zone");
        var appZone = Descendants(dock).Single(c => c.Name == "application-zone");
        var systemZone = Descendants(dock).Single(c => c.Name == "system-zone");
        var capsules = new[] { searchZone, appZone, systemZone }.Cast<DockCapsule>().ToArray();
        Check(capsules.Select(c => c.Name).Distinct().Count() == 3 &&
            capsules.All(c => c.CapsuleCornerRadius > 0 && c.CapsuleBorderColor != Color.Empty &&
                c.Padding.Horizontal > 0 && c.Margin.Horizontal > 0),
            "Search, application and system zones must render as separately padded capsules");
        Check(searchZone.Controls.Contains(buttons["document-search"]) &&
            appZone.Controls.Contains(buttons["explorer"]) &&
            systemZone.Controls.Contains(buttons["audio"]) && systemZone.Controls.Contains(buttons["connections"]),
            "Search, applications and system controls must occupy separate zones");
        Check(!systemZone.Controls.OfType<Button>().Any(b => b.AccessibleName == "Cerrar"),
            "Close command must remain outside the system zone");
        var divider = Descendants(dock).Single(c => c.Name == "system-divider");
        foreach (string theme in new[] { ThemeCatalog.DefaultId, "minimal-light" })
        {
            Select(dock, theme, true);
            Check(capsules.All(c => c.BackColor != dock.BackColor && c.Region != null),
                $"Theme {theme} must preserve the raised capsule surfaces and rounded clipping");
            Check(buttons["explorer"].BackColor == appZone.BackColor && buttons["explorer"].Image != null &&
                buttons["audio"].BackColor == systemZone.BackColor && buttons["audio"].Image != null,
                "Application and system controls must blend into their capsule surfaces while retaining artwork");
            foreach (bool vertical in new[] { false, true })
            {
                dock.SelectAppBarMode(vertical);
                Application.DoEvents();
                foreach (int dpi in new[] { 96, 120, 144, 192 })
                {
                    SetTestDpi(dock, dpi);
                    if (vertical)
                    {
                        // The fake Shell negotiates appbar bounds only on registration; refresh that
                        // negotiated width after the synthetic monitor-DPI transition.
                        dock.SelectAppBarMode(false);
                        dock.SelectAppBarMode(true);
                        Application.DoEvents();
                    }
                    CheckLayout(vertical);
                    var stateButton = buttons["explorer"];
                    var stateStyle = StudioStyle.From(new ThemeCatalog(dir).Load(theme));
                    buttons["document-search"].Focus();
                    foreach (var (state, count, minimized, active) in new[]
                    {
                        (DockWindowVisualState.Closed, 0, 0, false),
                        (DockWindowVisualState.Open, 1, 0, false),
                        (DockWindowVisualState.Active, 1, 0, true),
                        (DockWindowVisualState.Minimized, 1, 1, false)
                    })
                    {
                        stateButton.SetWindowState(count, minimized, active, stateStyle);
                        stateButton.Invalidate();
                        stateButton.Update();
                        using var stateImage = Capture(stateButton);
                        var band = new Rectangle(0, Math.Max(0, stateImage.Height - KeyboardIndicator.Scale(4, dpi)),
                            stateImage.Width, Math.Min(stateImage.Height, KeyboardIndicator.Scale(4, dpi)));
                        Rectangle mark = Rectangle.Empty;
                        for (int y = band.Top; y < band.Bottom; y++)
                        for (int x = band.Left; x < band.Right; x++)
                        {
                            var pixel = stateImage.GetPixel(x, y);
                            if (Math.Abs(pixel.R - stateButton.BackColor.R) + Math.Abs(pixel.G - stateButton.BackColor.G) +
                                Math.Abs(pixel.B - stateButton.BackColor.B) < 48) continue;
                            var point = new Rectangle(x, y, 1, 1);
                            mark = mark.IsEmpty ? point : Rectangle.Union(mark, point);
                        }
                        if (state == DockWindowVisualState.Closed)
                            Check(mark.IsEmpty, $"Closed icon must not have a window marker in {theme} at {dpi} DPI");
                        else
                        {
                            int maxWidth = KeyboardIndicator.Scale(state switch
                            {
                                DockWindowVisualState.Active => 14,
                                DockWindowVisualState.Minimized => 10,
                                _ => 6
                            }, dpi);
                            Check(!mark.IsEmpty && mark.Width <= maxWidth + KeyboardIndicator.Scale(4, dpi) &&
                                Math.Abs(mark.Left + mark.Right - stateImage.Width) <= 4 * KeyboardIndicator.Scale(1, dpi),
                                $"{state} must have one centered reserved marker in {theme} at {dpi} DPI: {mark}");
                        }
                    }
                    PointerModeClearsWifiFocus(dock, buttons["connections"], dpi, vertical, UpdateWifi);
                    Check(divider.Visible && !divider.TabStop && (divider.Width > divider.Height) == vertical &&
                        buttons["explorer"].Height == buttons["audio"].Height, $"Section geometry at {dpi} DPI");
                    Check(buttons["explorer"].TextImageRelation == TextImageRelation.Overlay &&
                        buttons["explorer"].Text.Length == 0 && buttons["explorer"].AccessibleName == "Explorador",
                        "Application tiles must stay compact while retaining accessible names");
                    if (!vertical)
                    {
                        using var clockImage = Capture(buttons["local-clock"]);
                        int left = Math.Min(clockImage.Width - 1,
                            (buttons["local-clock"].Image?.Width ?? 0) + dock.LogicalToDeviceUnits(8));
                        bool HasInk(int top, int bottom)
                        {
                            for (int y = top; y < bottom; y++)
                            for (int x = left; x < clockImage.Width; x++)
                            {
                                var pixel = clockImage.GetPixel(x, y);
                                var background = buttons["local-clock"].BackColor;
                                if (Math.Abs(pixel.R - background.R) + Math.Abs(pixel.G - background.G) +
                                    Math.Abs(pixel.B - background.B) > 48) return true;
                            }
                            return false;
                        }
                        int middle = clockImage.Height / 2;
                        Check(HasInk(0, middle) && HasInk(middle, clockImage.Height),
                            $"Horizontal dock must paint both time and date at {dpi} DPI");
                    }
                    if (vertical)
                    {
                        int maxArtwork = dock.LogicalToDeviceUnits(StudioStyle.AppBarIconSize);
                        foreach (var id in new[] { "document-search", "system-settings", "explorer", "audio", "connections" })
                            Check(buttons[id].Image!.Width <= maxArtwork, $"AppBar artwork too large: {id} at {dpi} DPI");
                    }
                }
                SetTestDpi(dock, (int)DesktopProbe.GetDpiForWindow(dock.Handle));
                Check((buttons["local-clock"].Image == null) == vertical, "Calendar and two-row clock");
                if (captureDirectory != null)
                {
                    Directory.CreateDirectory(captureDirectory);
                    using var picture = Capture(dock);
                    picture.Save(Path.Combine(captureDirectory, $"{theme}-{(vertical ? "appbar" : "flotante")}.png"),
                        System.Drawing.Imaging.ImageFormat.Png);
                    if (!vertical && theme == ThemeCatalog.DefaultId)
                    {
                        var application = buttons["explorer"];
                        var style = StudioStyle.From(new ThemeCatalog(dir).Load(theme));
                        foreach (var (state, count, minimized, active) in new[]
                        {
                            ("cerrada", 0, 0, false), ("abierta", 1, 0, false),
                            ("activa", 1, 0, true), ("minimizada", 1, 1, false)
                        })
                        {
                            application.SetWindowState(count, minimized, active, style);
                            application.Invalidate();
                            application.Update();
                            using var stateCapture = Capture(dock);
                            stateCapture.Save(Path.Combine(captureDirectory, $"minimal-dark-estado-{state}.png"),
                                System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                }
                var search = buttons["document-search"];
                search.Focus();
                dock.SetKeyboardNavigationMode(false);
                Application.DoEvents();
                Check(search.Focused && !search.ShowsKeyboardFocus,
                    "A control focus without keyboard navigation must not draw a selection frame");
                Check(Key(search, Keys.Tab), "Tab should move focus to the next dock control");
                var keyboardTarget = Descendants(dock).OfType<BarButton>().SingleOrDefault(button => button.Focused);
                Check(keyboardTarget != null && keyboardTarget != search,
                    "Tab should move focus to another dock control");
                var firstKeyboardTarget = keyboardTarget!;
                Check(dock.KeyboardNavigationMode && firstKeyboardTarget.ShowsKeyboardFocus,
                    "Keyboard navigation should display the frame on its focused target");
                Check(firstKeyboardTarget.NativeFocusCueSuppressed,
                    "Native ButtonBase focus cue must be suppressed to prevent a second frame");
                CheckFocusFrame(firstKeyboardTarget);
                if (captureDirectory != null)
                {
                    Directory.CreateDirectory(captureDirectory);
                    using var focusCapture = Capture(dock);
                    focusCapture.Save(Path.Combine(captureDirectory, $"{theme}-{(vertical ? "appbar" : "flotante")}-foco-tab.png"),
                        System.Drawing.Imaging.ImageFormat.Png);
                }
                SendMessageW(firstKeyboardTarget.Handle, 0x0200, 0, 0); // WM_MOUSEMOVE, no physical pointer movement
                Application.DoEvents();
                Check(firstKeyboardTarget.Focused && !firstKeyboardTarget.ShowsKeyboardFocus,
                    "Mouse modality must remove the keyboard frame without changing native focus");
                Check(Key(firstKeyboardTarget, Keys.Tab), "Second Tab should advance focus");
                var secondKeyboardTarget = Descendants(dock).OfType<BarButton>().SingleOrDefault(button => button.Focused);
                Check(secondKeyboardTarget != null && secondKeyboardTarget != firstKeyboardTarget && secondKeyboardTarget.ShowsKeyboardFocus,
                    "Keyboard frame should return to the newly focused control after mouse input");
                Check(Key(secondKeyboardTarget!, Keys.Shift | Keys.Tab) && firstKeyboardTarget.Focused && firstKeyboardTarget.ShowsKeyboardFocus,
                    "Shift+Tab should return focus and its frame to the previous control");
                var arrow = vertical ? Keys.Down : Keys.Right;
                Check(Key(firstKeyboardTarget, arrow) && Descendants(dock).OfType<BarButton>().Any(button => button.Focused && button.ShowsKeyboardFocus && button != firstKeyboardTarget),
                    "Main-axis arrows should move the keyboard frame to the next control");
                if (captureDirectory != null)
                {
                    var active = buttons["explorer"];
                    active.SetWindowState(1, 0, true, StudioStyle.From(new ThemeCatalog(dir).Load(theme)));
                    active.Focus();
                    dock.SetKeyboardNavigationMode(true);
                    Application.DoEvents();
                    using var activeFocusCapture = Capture(dock);
                    activeFocusCapture.Save(Path.Combine(captureDirectory, $"{theme}-{(vertical ? "appbar" : "flotante")}-activa-con-foco.png"),
                        System.Drawing.Imaging.ImageFormat.Png);
                    dock.SetKeyboardNavigationMode(false);
                    Application.DoEvents();
                    using var activeCapture = Capture(dock);
                    activeCapture.Save(Path.Combine(captureDirectory, $"{theme}-{(vertical ? "appbar" : "flotante")}-activa-sin-foco.png"),
                        System.Drawing.Imaging.ImageFormat.Png);
                    active.SetWindowState(0, 0, false, StudioStyle.From(new ThemeCatalog(dir).Load(theme)));
                }
                var focused = Descendants(dock).OfType<BarButton>().SingleOrDefault(button => button.Focused);
                Check(focused != null && Key(focused, Keys.Tab) && focused != Descendants(dock).OfType<BarButton>().SingleOrDefault(button => button.Focused),
                    "Tab should continue across the full dock after arrow navigation");
            }
            dock.SelectAppBarMode(false);
        }

        void CheckLayout(bool vertical)
        {
            var searchZoneBounds = searchZone.RectangleToScreen(searchZone.ClientRectangle);
            var appZoneBounds = appZone.RectangleToScreen(appZone.ClientRectangle);
            var systemZoneBounds = systemZone.RectangleToScreen(systemZone.ClientRectangle);
            if (vertical)
                Check(searchZoneBounds.Bottom <= appZoneBounds.Top && appZoneBounds.Bottom <= systemZoneBounds.Top + 1 &&
                    dock.Bounds.Bottom - systemZoneBounds.Bottom <= dock.LogicalToDeviceUnits(
                        StudioStyle.CapsuleGap + StudioStyle.CapsulePadding + StudioStyle.DockOuterPadding + 4),
                    $"AppBar zones must stack with system controls at the bottom; search={searchZoneBounds}; apps={appZoneBounds}; system={systemZoneBounds}; dock={dock.Bounds}");
            else
                Check(searchZoneBounds.Right <= appZoneBounds.Left && appZoneBounds.Right <= systemZoneBounds.Left,
                    "Floating zones must run search, applications and system from left to right");
            foreach (var button in buttons.Values)
            {
                var rect = button.RectangleToScreen(button.ClientRectangle);
                var dockClient = dock.RectangleToScreen(dock.ClientRectangle);
                Check(dockClient.Contains(rect) && buttons.Values.All(other => button == other ||
                    !rect.IntersectsWith(other.RectangleToScreen(other.ClientRectangle))),
                    $"Button layout: {button.Name} at {dock.DeviceDpi} DPI; button={rect}; dockClient={dockClient}; zone={button.Parent?.Bounds}");
            }
            Check(buttons["explorer"].Size == buttons["notepad"].Size && buttons["explorer"].Size == buttons["calculator"].Size,
                "Pinned application buttons do not have a uniform size");
            if (dock.IsAppBarRegistered)
            {
                var systemBounds = systemZone.RectangleToScreen(systemZone.ClientRectangle);
                var appBounds = appZone.RectangleToScreen(appZone.ClientRectangle);
                Check(systemBounds.Bottom <= dock.ClientRectangle.Bottom + dock.Top &&
                    appBounds.Bottom <= systemBounds.Top + 1, "AppBar system controls must follow the application zone at the bottom");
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
