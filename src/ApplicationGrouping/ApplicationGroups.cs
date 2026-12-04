using Personalization;
using WindowTracking;
using ApplicationIdentity = WindowTracking.ApplicationIdentity;

namespace ApplicationGrouping;

public readonly record struct ApplicationGroupKey(ApplicationIdentity? Application, WindowInstance? SeparateWindow = null);
public sealed record PinnedLauncher(string Id, DockIcon Icon);

public interface IGroupLauncher
{
    string Id { get; }
    string Target { get; }
    string? AppId { get; }
    DockIcon Icon { get; }
    bool IsVisible(Profile profile);
}

// Resolution order: profile, theme, built-in artwork, representative window (temporary groups),
// generic fallback. These references never own graphics resources.
public sealed record GroupIcon(string? ProfileIcon = null, string? ThemeIcon = null,
    DockIcon? BuiltIn = null, WindowInstance? Window = null);

public sealed class ApplicationGroup
{
    private readonly Dictionary<WindowInstance, TrackedWindow> members = [];
    internal ApplicationGroup(ApplicationGroupKey key) => Key = key;
    public ApplicationGroupKey Key { get; }
    public PinnedLauncher? Launcher { get; internal set; }
    public bool IsPinned => Launcher != null;
    public IReadOnlyCollection<TrackedWindow> Windows => members.Values;
    public int Count => members.Count;
    public int MinimizedCount => members.Values.Count(window => window.IsMinimized);
    public TrackedWindow? ActiveWindow => members.Values.FirstOrDefault(window => window.IsActive);
    internal GroupIcon ConfiguredIcon { get; set; } = new();
    public GroupIcon Icon => IsPinned ? ConfiguredIcon : ConfiguredIcon with { Window = members.Values.FirstOrDefault()?.Instance };

    internal void Set(TrackedWindow window)
    {
        if (!members.TryGetValue(window.Instance, out var previous) || previous != window)
            members[window.Instance] = window;
    }
    internal void Remove(WindowInstance instance) => members.Remove(instance);
    internal void Clear() { members.Clear(); Launcher = null; ConfiguredIcon = new(); }
}

/// <summary>In-memory projection, owned by a single consumer. No UI objects, subscriptions or native handles.</summary>
public sealed class ApplicationGroups : IDisposable
{
    private readonly Dictionary<ApplicationIdentity, ApplicationIdentity> aliases = [];
    private readonly Dictionary<ApplicationGroupKey, ApplicationGroup> groups = [];
    private readonly Dictionary<ApplicationGroupKey, GroupIcon> icons = [];
    private readonly Dictionary<WindowInstance, ApplicationGroup> membership = [];
    private readonly IGroupLauncher[] launchers;
    private bool disposed;
    public IReadOnlyCollection<ApplicationGroup> Groups => groups.Values;
    public long Revision { get; private set; }

    public ApplicationGroups(IEnumerable<IGroupLauncher> launchers)
    {
        this.launchers = launchers.ToArray();
        foreach (var launcher in this.launchers)
        {
            var executable = Executable(launcher);
            if (ApplicationIdentity.FromAppId(launcher.AppId) is {} appId)
                aliases.Add(executable, appId);
        }
    }

    private static ApplicationIdentity Executable(IGroupLauncher launcher) =>
        ApplicationIdentity.FromExecutable(launcher.Target) ?? throw new ArgumentException("Expected a full executable path.");

    private ApplicationGroupKey KeyFor(ApplicationIdentity id) => new(aliases.GetValueOrDefault(id, id));

    public void SetProfile(Profile profile, Theme theme)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        foreach (var launcher in launchers)
        {
            var key = KeyFor(Executable(launcher));
            icons[key] = new(profile.Icons.Get(launcher.Icon), theme.Icons.Get(launcher.Icon), launcher.Icon);
            bool pinned = launcher.IsVisible(profile);
            var group = pinned ? GetOrCreate(key) : groups.GetValueOrDefault(key);
            if (group == null) continue;
            group.ConfiguredIcon = icons[key];
            group.Launcher = pinned ? new(launcher.Id, launcher.Icon) : null;
            RemoveIfEmpty(group);
        }
    }

    public void Reconcile(WindowSnapshot snapshot)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (snapshot.Revision <= Revision) return;
        var seen = new HashSet<WindowInstance>();
        foreach (var window in snapshot.Windows)
        {
            var instance = window.Instance;
            seen.Add(instance);
            var key = window.Application == null ? new ApplicationGroupKey(null, instance) : KeyFor(window.Application);
            if (!membership.TryGetValue(instance, out var group) || group.Key != key)
            {
                if (group != null) RemoveMember(group, instance);
                membership[instance] = group = GetOrCreate(key);
            }
            group.Set(window);
        }
        foreach (var instance in membership.Keys.Where(id => !seen.Contains(id)).ToArray())
        {
            RemoveMember(membership[instance], instance);
            membership.Remove(instance);
        }
        Revision = snapshot.Revision;
    }

    private ApplicationGroup GetOrCreate(ApplicationGroupKey key)
    {
        if (!groups.TryGetValue(key, out var group))
        {
            group = new(key);
            if (icons.TryGetValue(key, out var icon)) group.ConfiguredIcon = icon;
            groups.Add(key, group);
        }
        return group;
    }

    private void RemoveMember(ApplicationGroup group, WindowInstance instance)
    {
        group.Remove(instance);
        RemoveIfEmpty(group);
    }

    private void RemoveIfEmpty(ApplicationGroup group)
    {
        if (!group.IsPinned && group.Count == 0) groups.Remove(group.Key);
    }

    public void Dispose()
    {
        disposed = true;
        foreach (var group in groups.Values) group.Clear();
        groups.Clear();
        membership.Clear();
        icons.Clear();
    }
}
