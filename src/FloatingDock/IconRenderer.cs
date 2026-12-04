using Personalization;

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
        (app == DockIcon.Explorer ? VisualCatalog.Current?.Render(DockArtwork.Explorer, size, StudioStyle.From(theme).Artwork) : null)
        ?? DockIcons.Render(app, size);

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
