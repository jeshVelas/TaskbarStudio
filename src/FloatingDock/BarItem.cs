using System.Diagnostics;
using ApplicationGrouping;
using Personalization;
using WindowTracking;

namespace FloatingDock;

// A source supplies stable identity, presentation data and an activation command.
// The surface never interprets an executable path or a window handle.
internal interface IBarItem
{
    string Id { get; }
    string Label { get; }
    bool IsVisible(Profile profile);
    Bitmap CreateIcon(IconRenderer renderer, Profile profile, Theme theme, int size);
    bool CanActivate => true;
    void Activate();
}

internal sealed record LauncherItem(string Id, string Label, DockIcon Icon, string Target, string? AppId = null) : IBarItem, IGroupLauncher
{
    internal static IReadOnlyList<IBarItem> BuiltIns { get; } = [
        new LauncherItem("notepad", "Bloc de notas", DockIcon.Notepad, Path.Combine(Environment.SystemDirectory, "notepad.exe"),
            "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"),
        new LauncherItem("calculator", "Calculadora", DockIcon.Calculator, Path.Combine(Environment.SystemDirectory, "calc.exe"),
            "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
        new LauncherItem("explorer", "Explorador", DockIcon.Explorer,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "Microsoft.Windows.Explorer")
    ];

    public bool IsVisible(Profile profile) => Icon switch
    {
        DockIcon.Notepad => profile.Shortcuts.Notepad,
        DockIcon.Calculator => profile.Shortcuts.Calculator,
        DockIcon.Explorer => profile.Shortcuts.Explorer,
        _ => false
    };

    public Bitmap CreateIcon(IconRenderer renderer, Profile profile, Theme theme, int size)
        => renderer.Render(Icon, profile, theme, size);

    public void Activate() => Process.Start(new ProcessStartInfo(Target) { UseShellExecute = true })?.Dispose();
}

internal sealed class GroupBarItem(ApplicationGroup group, Action<GroupBarItem> activate) : IBarItem, IDisposable
{
    public ApplicationGroup Group { get; set; } = group;
    public IBarItem? Launcher { get; set; }
    internal Bitmap? WindowIcon { get; private set; }
    public string Id => Group.Launcher?.Id ?? (Group.Key.Application is {} app
        ? $"group_{app.Kind}_{app.Value}" : $"window_{Group.Key.SeparateWindow?.Lifetime}");
    public string Label
    {
        get
        {
            if (Launcher != null) return Launcher.Label;
            var first = Group.Windows.FirstOrDefault();
            if (Group.Count > 1 && first?.ProcessName is { Length: > 0 } name &&
                !name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)) return name;
            return WindowLabel(first);
        }
    }
    public static string WindowLabel(TrackedWindow? window) =>
        string.IsNullOrWhiteSpace(window?.Title) ? "Ventana sin título" : window.Title.ReplaceLineEndings(" ");
    public bool IsVisible(Profile profile) => Group.IsPinned || Group.Count != 0;
    public void Activate() => activate(this);
    public Bitmap CreateIcon(IconRenderer renderer, Profile profile, Theme theme, int size)
    {
        var icon = Group.Icon;
        var preferred = renderer.RenderOverride(icon.ProfileIcon, icon.ThemeIcon, size);
        if (preferred != null) return preferred;
        if (icon.BuiltIn is DockIcon builtin) return IconRenderer.RenderBuiltIn(builtin, theme, size);
        var identified = IconRenderer.RenderIdentifiedApplication(Group.Key.Application, Group.Windows, theme, size);
        if (identified != null) return identified;
        return WindowIcon != null ? new Bitmap(WindowIcon, size, size) :
            WindowIconProvider.CreateFallback(size, theme, Group.Count > 0 && Group.MinimizedCount == Group.Count);
    }
    public void SetWindowIcon(Bitmap? bitmap) { WindowIcon?.Dispose(); WindowIcon = bitmap; }
    public void Dispose() => SetWindowIcon(null);
}
