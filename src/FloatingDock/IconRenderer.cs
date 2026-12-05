using Personalization;
using WindowTracking;

namespace FloatingDock;

// The cache owns managed pixel arrays. Each control owns its rendered Bitmap.
internal sealed class IconRenderer(IconResources resources)
{
    private readonly Dictionary<(bool Theme, string Id), byte[]?> cache = new();
    private readonly Queue<(bool Theme, string Id)> order = new();

    internal void Clear()
    {
        cache.Clear();
        order.Clear();
    }

    internal Bitmap Render(DockIcon app, Profile profile, Theme theme, int size, ProfileDraft? draft = null)
    {
        return RenderOverride(profile.Icons.Get(app), theme.Icons.Get(app), size, draft) ?? RenderBuiltIn(app, theme, size);
    }

    internal static Bitmap RenderBuiltIn(DockIcon app, Theme theme, int size) =>
        VisualCatalog.Current?.RenderLauncher(app, size, StudioStyle.From(theme).Artwork)
        ?? DockIcons.Render(app, size);

    internal static bool HasIdentifiedApplicationIcon(WindowTracking.ApplicationIdentity? identity,
        IEnumerable<WindowTracking.TrackedWindow> windows)
    {
        string? resource = VisualCatalog.ResolveIdentifiedApplicationResource(identity, windows);
        return resource != null && VisualCatalog.Current?.HasIdentifiedApplicationArtwork(resource) == true;
    }

    internal static Bitmap? RenderIdentifiedApplication(WindowTracking.ApplicationIdentity? identity,
        IEnumerable<WindowTracking.TrackedWindow> windows, Theme theme, int size)
    {
        string? resource = VisualCatalog.ResolveIdentifiedApplicationResource(identity, windows);
        return resource == null ? null :
            VisualCatalog.Current?.RenderIdentifiedApplication(resource, size, StudioStyle.From(theme).Artwork);
    }

    internal Bitmap? RenderOverride(string? id, string? themeId, int size, ProfileDraft? draft = null)
    {
        byte[]? pixels = id == null ? null : draft?.PendingPixels(id) ?? Get(false, id);
        if (pixels == null && themeId != null) pixels = Get(true, themeId);
        return pixels == null ? null : IconImage.Render(pixels, size);
    }

    private byte[]? Get(bool theme, string id)
    {
        var key = (theme, id);
        if (cache.TryGetValue(key, out var pixels)) return pixels;
        try { pixels = theme ? IconImage.Decode(resources.ReadThemePng(id), ico: false) : resources.ReadPixels(id); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { pixels = null; }
        if (order.Count == 12) cache.Remove(order.Dequeue());
        order.Enqueue(key);
        cache.Add(key, pixels);
        return pixels;
    }
}
