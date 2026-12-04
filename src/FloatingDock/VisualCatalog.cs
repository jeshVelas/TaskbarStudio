using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Personalization;

namespace FloatingDock;

internal enum DockArtwork { Search, Explorer, Settings, Calendar, Wifi, Volume }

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
    internal static Task<VisualCatalog> Loading { get; } = Task.Run(() =>
        Load(name => typeof(VisualCatalog).Assembly.GetManifestResourceStream($"FloatingDock.Artwork.{name}.png")));
    internal static VisualCatalog? Current => Loading.IsCompletedSuccessfully ? Loading.Result : null;
    private readonly Dictionary<DockArtwork, byte[]> sources = new();

    internal static VisualCatalog Load(Func<string, Stream?> open)
    {
        var catalog = new VisualCatalog();
        foreach (var (key, name) in Files)
        {
            try
            {
                using var stream = open(name);
                if (stream == null) continue;
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                catalog.sources.Add(key, IconImage.Decode(buffer.ToArray(), ico: false));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            { /* Other artwork and the control's fallback remain available. */ }
        }
        return catalog;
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
}
