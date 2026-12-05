using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Personalization;

namespace FloatingDock;

internal enum DockArtwork { Search, Explorer, Settings, Calendar, Wifi, Volume }
internal enum VolumeFrame { Muted, Level10, Level50, Level80, Level100 }

// The shared catalog owns managed BGRA buffers only. Each call transfers a new bitmap to its caller.
internal sealed class VisualCatalog
{
    private static readonly Dictionary<DockArtwork, string> Files = new()
    {
        [DockArtwork.Search] = "02_busqueda",
        [DockArtwork.Explorer] = "04_explorador_archivos",
        [DockArtwork.Settings] = "07_ajustes",
        [DockArtwork.Calendar] = "12_calendario",
        [DockArtwork.Wifi] = "13_wifi",
        [DockArtwork.Volume] = "15_volumen"
    };
    private static readonly Dictionary<VolumeFrame, string> VolumeFiles = new()
    {
        [VolumeFrame.Muted] = "01_volumen_mute",
        [VolumeFrame.Level10] = "02_volumen_10",
        [VolumeFrame.Level50] = "03_volumen_50",
        [VolumeFrame.Level80] = "04_volumen_80",
        [VolumeFrame.Level100] = "05_volumen_100"
    };
    private static readonly Dictionary<DockArtwork, string> TaskbarFiles = new()
    {
        [DockArtwork.Search] = "02_busqueda",
        [DockArtwork.Explorer] = "05_explorador",
        [DockArtwork.Settings] = "06_ajustes",
        [DockArtwork.Calendar] = "29_calendario",
        [DockArtwork.Wifi] = "07_wifi",
        [DockArtwork.Volume] = "09_volumen"
    };
    private static readonly Dictionary<DockIcon, string> LauncherFiles = new()
    {
        [DockIcon.Notepad] = "31_notas",
        [DockIcon.Calculator] = "28_calculadora"
    };
    // Exact executable basenames only; shared browser hosts and generic helpers are excluded.
    // PublicFallback has no application artwork; LocalFull embeds it only from the pending local packages.
    private static readonly Dictionary<string, string> IdentifiedApplicationFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["brave.exe"] = "13_brave",
        ["notepad.exe"] = "31_notas",
        ["winword.exe"] = "01_word",
        ["excel.exe"] = "02_excel",
        ["powerpnt.exe"] = "03_powerpoint",
        ["onenote.exe"] = "04_onenote",
        ["outlook.exe"] = "05_outlook",
        ["olk.exe"] = "05_outlook",
        ["firefox.exe"] = "14_firefox",
        ["whatsapp.exe"] = "15_whatsapp",
        ["discord.exe"] = "16_discord",
        ["telegram.exe"] = "17_telegram",
        ["teams.exe"] = "18_teams",
        ["ms-teams.exe"] = "18_teams",
        ["zoom.exe"] = "19_zoom",
        ["code.exe"] = "20_vscode",
        ["windowsterminal.exe"] = "21_terminal",
        ["githubdesktop.exe"] = "22_github",
        ["spotify.exe"] = "24_spotify",
        ["vlc.exe"] = "25_vlc"
    };
    internal static Task<VisualCatalog> Loading { get; } = Task.Run(() =>
        Load(name => typeof(VisualCatalog).Assembly.GetManifestResourceStream($"FloatingDock.Artwork.{name}.png")));
    internal static VisualCatalog? Current => Loading.IsCompletedSuccessfully ? Loading.Result : null;
    private readonly Dictionary<DockArtwork, byte[]> sources = new();
    private readonly Dictionary<VolumeFrame, byte[]> volumeFrames = new();
    private readonly Dictionary<DockIcon, byte[]> launcherSources = new();
    private readonly Dictionary<string, byte[]> identifiedApplicationSources = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> attemptedIdentifiedApplicationSources = new(StringComparer.OrdinalIgnoreCase);
    private Func<string, Stream?>? openIdentifiedApplicationResource;
    internal int LoadedVolumeFrameCount => volumeFrames.Count;
    internal int LoadedLauncherArtworkCount => launcherSources.Count + identifiedApplicationSources.Count;
    internal int LoadedArtworkCount => sources.Count;

    internal static VisualCatalog Load(Func<string, Stream?> open)
    {
        var catalog = new VisualCatalog();
        foreach (var (key, name) in Files)
        {
            byte[]? pixels = TaskbarFiles.TryGetValue(key, out var preferred)
                ? LoadPixels(open, "Taskbar." + preferred) : null;
            pixels ??= LoadPixels(open, name);
            if (pixels != null) catalog.sources.Add(key, pixels);
        }
        foreach (var (key, name) in LauncherFiles)
            if (LoadPixels(open, "App." + name) is {} pixels)
                catalog.launcherSources.Add(key, pixels);
        catalog.openIdentifiedApplicationResource = open;
        foreach (var (key, name) in VolumeFiles)
            if (LoadPixels(open, "Volume." + name) is {} pixels)
                catalog.volumeFrames.Add(key, pixels);
        return catalog;
    }

    private static byte[]? LoadPixels(Func<string, Stream?> open, string name)
    {
        try
        {
            using var stream = open(name);
            if (stream == null) return null;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return IconImage.Decode(buffer.ToArray(), ico: false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            return null;
        }
    }

    internal Bitmap? RenderLauncher(DockIcon icon, int size, Color ink)
    {
        if (icon == DockIcon.Explorer) return Render(DockArtwork.Explorer, size, ink);
        if (!launcherSources.TryGetValue(icon, out var pixels)) return null;
        return RenderTinted(pixels, size, ink);
    }

    internal static string? ResolveIdentifiedApplicationResource(WindowTracking.ApplicationIdentity? identity,
        IEnumerable<WindowTracking.TrackedWindow> windows)
    {
        var members = windows.ToArray();
        if (identity is not { Kind: WindowTracking.ApplicationIdentityKind.Executable } || members.Length == 0)
            return null;
        string executable = Path.GetFileName(identity.Value);
        if (!IdentifiedApplicationFiles.TryGetValue(executable, out var resource)) return null;
        string expectedProcess = Path.GetFileNameWithoutExtension(executable);
        return members.All(window => string.Equals(window.ProcessName, expectedProcess,
            StringComparison.OrdinalIgnoreCase)) ? resource : null;
    }

    internal bool HasIdentifiedApplicationArtwork(string resourceName)
    {
        if (!IdentifiedApplicationFiles.Values.Contains(resourceName, StringComparer.OrdinalIgnoreCase)) return false;
        if (identifiedApplicationSources.ContainsKey(resourceName)) return true;
        if (attemptedIdentifiedApplicationSources.Add(resourceName) && openIdentifiedApplicationResource != null &&
            LoadPixels(openIdentifiedApplicationResource, "App." + resourceName) is {} pixels)
            identifiedApplicationSources.Add(resourceName, pixels);
        return identifiedApplicationSources.ContainsKey(resourceName);
    }

    internal Bitmap? RenderIdentifiedApplication(string resourceName, int size, Color ink) =>
        HasIdentifiedApplicationArtwork(resourceName) && identifiedApplicationSources.TryGetValue(resourceName, out var pixels)
            ? RenderTinted(pixels, size, ink) : null;

    private static Bitmap RenderTinted(byte[] pixels, int size, Color ink)
    {
        const int side = IconResources.Side;
        var result = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(result);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var tint = new ImageAttributes();
        tint.SetColorMatrix(new ColorMatrix { Matrix00 = 0, Matrix11 = 0, Matrix22 = 0,
            Matrix40 = ink.R / 255f, Matrix41 = ink.G / 255f, Matrix42 = ink.B / 255f });
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var source = new Bitmap(side, side, side * 4, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject());
            graphics.DrawImage(source, new Rectangle(0, 0, size, size), 0, 0, side, side, GraphicsUnit.Pixel, tint);
        }
        catch
        {
            result.Dispose();
            throw;
        }
        finally { handle.Free(); }
        return result;
    }

    internal static VolumeFrame? SelectVolumeFrame(int? percent, bool? muted, bool hasDevice = true)
    {
        if (!hasDevice) return null;
        if (muted == true) return VolumeFrame.Muted;
        if (muted != false || percent is null || percent <= 0) return null;
        return percent < 30 ? VolumeFrame.Level10 : percent < 65 ? VolumeFrame.Level50 :
            percent < 90 ? VolumeFrame.Level80 : VolumeFrame.Level100;
    }

    internal Bitmap? Render(DockArtwork key, int size, Color ink, bool? muted = false)
    {
        if (!sources.TryGetValue(key, out var pixels)) return null;
        const int side = IconResources.Side;
        var result = new Bitmap(size, size);
        using var g = Graphics.FromImage(result);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var tint = new ImageAttributes();
        tint.SetColorMatrix(new ColorMatrix { Matrix00 = 0, Matrix11 = 0, Matrix22 = 0,
            Matrix40 = ink.R / 255f, Matrix41 = ink.G / 255f, Matrix42 = ink.B / 255f });
        // Read the immutable managed image directly; no decoding or full-size copy on theme changes.
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var source = new Bitmap(side, side, side * 4, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject());
            bool coneOnly = key == DockArtwork.Volume && muted != false;
            // The source has a gap between the cone and waves at x=15/24.
            int width = coneOnly ? side * 15 / 24 : side;
            int offset = coneOnly && muted == null ? size / 7 : 0;
            var target = new Rectangle(offset, 0, (int)Math.Round(size * width / (double)side), size);
            g.DrawImage(source, target, 0, 0, width, side, GraphicsUnit.Pixel, tint);
        }
        finally { handle.Free(); }
        if (key == DockArtwork.Volume && muted == true)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 24f, size / 24f);
            using var pen = new Pen(ink, 1.7f);
            g.DrawLine(pen, 16, 10, 21, 15);
            g.DrawLine(pen, 16, 15, 21, 10);
        }
        return result;
    }

    internal Bitmap? RenderVolume(int size, Color ink, int? percent, bool? muted, bool hasDevice = true)
    {
        byte[]? pixels = null;
        VolumeFrame? selected = SelectVolumeFrame(percent, muted, hasDevice);
        if (selected is {} frame) volumeFrames.TryGetValue(frame, out pixels);
        bool usesFrame = pixels != null;
        if (pixels == null) sources.TryGetValue(DockArtwork.Volume, out pixels);
        if (pixels == null) return null;
        const int side = IconResources.Side;
        bool silent = hasDevice && muted == true;
        bool unknown = hasDevice && !silent && (muted is null || percent is null);
        bool coneOnly = !usesFrame && (!hasDevice || silent || percent == 0 || unknown);
        int sourceWidth = coneOnly ? side * 15 / 24 : side;
        int targetWidth = coneOnly ? Math.Max(1, (int)Math.Round(size * .82)) : size;
        var result = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(result);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var tint = new ImageAttributes();
        tint.SetColorMatrix(new ColorMatrix { Matrix00 = 0, Matrix11 = 0, Matrix22 = 0,
            Matrix40 = ink.R / 255f, Matrix41 = ink.G / 255f, Matrix42 = ink.B / 255f });
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var source = new Bitmap(side, side, side * 4, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject());
            var target = new Rectangle(0, 0, targetWidth, size);
            graphics.DrawImage(source, target, 0, 0, sourceWidth, side, GraphicsUnit.Pixel, tint);
        }
        finally { handle.Free(); }

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.ScaleTransform(size / 24f, size / 24f);
        if (silent && !usesFrame)
        {
            using var cross = new Pen(ink, 1.7f);
            graphics.DrawLine(cross, 16, 10, 21, 15);
            graphics.DrawLine(cross, 16, 15, 21, 10);
        }
        else if (!hasDevice || unknown || percent == 0)
        {
            string mark = !hasDevice ? "–" : unknown ? "?" : "0";
            using var font = new Font(FontFamily.GenericSansSerif, 7, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(ink);
            graphics.DrawString(mark, font, brush, 17, 15, StringFormat.GenericTypographic);
        }
        return result;
    }
}
