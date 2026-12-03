using ApplicationGrouping;
using WindowTracking;

namespace FloatingDock;

internal sealed partial class DockForm
{
    private sealed record GroupView(string Label, string? LauncherId, int Count, int Minimized, bool Active, GroupIcon Icon);
    private sealed class GroupEntry(GroupBarItem item, BarButton button, GroupWindowMenu menu)
    {
        public GroupBarItem Item { get; } = item;
        public BarButton Button { get; } = button;
        public GroupWindowMenu Menu { get; } = menu;
        public GroupView? View { get; set; }
        public bool NeedsWindowIcon { get; set; }
    }

    private readonly Dictionary<ApplicationGroupKey, GroupEntry> groupEntries = [];
    private int groupUpdatePosted;

    private void SynchronizeLatest()
    {
        if (stopping || Disposing || IsDisposed) return;
        if (windowTracker.SnapshotAfter(ApplicationGroups.Revision) is not {} snapshot) return;
        ApplicationGroups.Reconcile(snapshot);
        if (SynchronizeGroups(false))
        {
            FitToArea(Screen.FromControl(this).WorkingArea);
            PositionDock();
        }
    }

    private bool SynchronizeGroups(bool forceStyle)
    {
        bool reorder = forceStyle, resized = false;
        var live = ApplicationGroups.Groups.Select(group => group.Key).ToHashSet();
        foreach (var key in groupEntries.Keys.Where(key => !live.Contains(key)).ToArray())
        {
            RemoveGroup(key);
            reorder = true;
        }
        foreach (var group in ApplicationGroups.Groups)
        {
            if (!groupEntries.TryGetValue(group.Key, out var entry))
            {
                var item = new GroupBarItem(group, ActivateGroup);
                var button = new BarButton { AccessibleRole = AccessibleRole.PushButton, UseMnemonic = false,
                    TextImageRelation = TextImageRelation.ImageAboveText, Tag = item };
                var menu = new GroupWindowMenu(button, item, SynchronizeLatest,
                    (instance, action) => ExecuteSelection(item, instance, action));
                menu.Opening += (_, _) => CloseNetworkAndAudio();
                entry = new(item, button, menu);
                groupEntries.Add(group.Key, entry);
                button.Click += (_, _) => ActivateItem(item);
                row.Controls.Add(button);
                reorder = true;
            }

            entry.Item.Group = group;
            entry.Item.Launcher = group.Launcher == null ? null : catalog.First(i => i.Id == group.Launcher.Id);
            var view = new GroupView(entry.Item.Label, group.Launcher?.Id, group.Count, group.MinimizedCount,
                group.ActiveWindow != null, group.Icon);
            var previous = entry.View;
            if (previous != view || forceStyle)
            {
                if (view.LauncherId != previous?.LauncherId) reorder = true;
                if (view.Icon.Window != previous?.Icon.Window)
                {
                    entry.Item.SetWindowIcon(null);
                    entry.NeedsWindowIcon = view.Icon.Window.HasValue;
                }
                entry.View = view;
                var size = entry.Button.Size;
                UpdateGroupButton(entry, view, forceStyle || previous?.Label != view.Label);
                resized |= size != entry.Button.Size;
                bool genericIcon = view.Icon.BuiltIn == null && entry.Item.WindowIcon == null;
                if (forceStyle || view.Icon != previous?.Icon || entry.Button.Image == null ||
                    (genericIcon && previous != null && (previous.Minimized == previous.Count) != (view.Minimized == view.Count)))
                    RefreshGroupIcon(entry);
            }
            entry.Menu.RefreshOpenMenu();
        }
        if (reorder) OrderGroupButtons();
        StartIconLoads();
        return reorder || resized;
    }

    private void OrderGroupButtons()
    {
        int index = 1; // grip stays first
        foreach (var (_, button) in launchers) Place(button);
        foreach (var launcher in catalog)
            if (groupEntries.Values.FirstOrDefault(e => e.Item.Launcher == launcher) is {} pinned) Place(pinned.Button);
        bool hasTemporary = groupEntries.Values.Any(e => !e.Item.Group.IsPinned);
        windowSeparator.Visible = hasTemporary;
        windowHeader.Visible = hasTemporary && !appBarRegistered;
        Place(windowSeparator);
        Place(windowHeader);
        foreach (var entry in groupEntries.Values.Where(e => !e.Item.Group.IsPinned)) Place(entry.Button);
        Place(audioButton);
        Place(connectionsButton);
        Place(systemButton);
        Place(clockButton);
        Place(searchButton);
        Place(close);
        UpdateTabOrder();

        void Place(Control control)
        {
            if (row.Controls.GetChildIndex(control) != index) row.Controls.SetChildIndex(control, index);
            index++;
        }
    }

    private void UpdateGroupButton(GroupEntry entry, GroupView view, bool style)
    {
        var button = entry.Button;
        var ink = highContrast ? SystemColors.ControlText : ColorTranslator.FromHtml(theme.Colors.Text);
        var surface = highContrast ? SystemColors.Control : ColorTranslator.FromHtml(theme.Colors.Button);
        bool allMinimized = view.Count > 0 && view.Minimized == view.Count;
        if (style)
        {
            var layout = theme.Layout;
            int size = LogicalToDeviceUnits(layout.IconSize);
            int gap = LogicalToDeviceUnits(layout.Gap);
            var margin = new Padding(gap / 2, gap / 2, gap - gap / 2, gap - gap / 2);
            button.Text = ShowLabels ? Ellipsize(view.Label, LogicalToDeviceUnits(180), Font) : string.Empty;
            int minimum = LogicalToDeviceUnits(layout.ButtonWidth);
            int width = appBarRegistered ? AppBarControlWidth(margin) : ShowLabels
                ? Math.Max(minimum, TextRenderer.MeasureText(button.Text, Font).Width + LogicalToDeviceUnits(8))
                : size + LogicalToDeviceUnits(16);
            button.MinimumSize = new Size(ShowLabels ? minimum : width, 0);
            button.Size = new Size(width, size + LogicalToDeviceUnits(12) + (ShowLabels ? Font.Height : 0));
            button.Margin = margin;
            button.FlatStyle = highContrast ? FlatStyle.Standard : FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.UseVisualStyleBackColor = highContrast;
            button.BackColor = surface;
            button.FlatAppearance.MouseOverBackColor = BarAppearance.Mix(surface, ink, 10);
            button.FlatAppearance.MouseDownBackColor = BarAppearance.Mix(surface, ink, 22);
        }
        button.Name = entry.Item.Id;
        string name = view.Count > 1 ? $"{view.Label}, grupo de {view.Count} ventanas" : view.Label;
        if (button.AccessibleName != name) button.AccessibleName = name;
        button.SetWindowState(view.Count, view.Minimized, view.Active);
        button.ForeColor = ink;
        var border = view.Active ? SystemColors.Highlight : BarAppearance.Mix(surface, ColorTranslator.FromHtml(theme.Colors.Border), 24);
        button.SetOutline(BackColor, border);
        string action = view.Count switch
        {
            0 => "Abrir aplicación",
            1 => allMinimized ? "Restaurar ventana" : "Activar ventana",
            _ => "Elegir ventana"
        };
        string details = view.LauncherId == null ? "Grupo temporal" : "Acceso fijado";
        if (view.Count == 1) details += " · 1 ventana abierta";
        if (view.Count > 1) details += $" · {view.Count} ventanas abiertas";
        if (view.Active) details += " · activa";
        if (view.Minimized == 1) details += " · 1 minimizada";
        if (view.Minimized > 1) details += $" · {view.Minimized} minimizadas";
        string description = $"{details} · {action}";
        button.SetActionDescription(action, description);
        string tip = $"{view.Label} · {description}";
        if (toolTips.GetToolTip(button) != tip) toolTips.SetToolTip(button, tip);
        button.ContextMenuStrip = view.Count == 0 ? null : entry.Menu;
    }

    private void ActivateGroup(GroupBarItem item)
    {
        var group = item.Group;
        int count = group.Count;
        var single = count == 1 ? group.Windows.Single().Instance : (WindowInstance?)null;
        SynchronizeLatest();
        if (!groupEntries.TryGetValue(group.Key, out var entry) || entry.Item != item || stopping) return;
        if (single is {} instance) ExecuteSelection(item, instance, GroupWindowAction.Activate);
        else if (count == 0 && item.Group.Count == 0) item.Launcher?.Activate();
        else if (item.Group.Count > 1) entry.Menu.ShowPicker();
    }

    private void ExecuteSelection(GroupBarItem item, WindowInstance instance, GroupWindowAction action)
    {
        SynchronizeLatest();
        if (stopping || !groupEntries.TryGetValue(item.Group.Key, out var entry) || entry.Item != item) return;
        if (item.Group.Windows.FirstOrDefault(w => w.Instance == instance) is not {} target) return;
        QueueWindowAction(item.Group.Key, target, action switch
        {
            GroupWindowAction.Minimize => windowActions.Minimize,
            GroupWindowAction.Restore => windowActions.Restore,
            _ => windowActions.Activate
        });
    }

    private void RefreshGroupIcon(GroupEntry entry)
    {
        var previous = entry.Button.Image;
        entry.Button.Image = entry.Item.CreateIcon(icons, profile, theme, LogicalToDeviceUnits(theme.Layout.IconSize));
        previous?.Dispose();
    }

    private void StartIconLoads()
    {
        if (stopping || !IsHandleCreated) return;
        foreach (var entry in groupEntries.Values)
        {
            if (activeIconLoads >= 2) break;
            if (!entry.NeedsWindowIcon || entry.View?.Icon.Window is not {} instance) continue;
            entry.NeedsWindowIcon = false;
            activeIconLoads++;
            LoadGroupIcon(entry, instance);
        }
    }

    private void LoadGroupIcon(GroupEntry entry, WindowInstance instance)
    {
        var token = backgroundWork.Token;
        _ = Task.Run(() => WindowIconProvider.TryLoad(instance.Handle, token), token).ContinueWith(task =>
        {
            var icon = task.Status == TaskStatus.RanToCompletion ? task.Result : null;
            lock (iconGate)
            {
                if (stopping) { icon?.Dispose(); return; }
                if (icon != null) pendingWindowIcons.TryAdd(icon, 0);
            }
            try
            {
                BeginInvoke(() =>
                {
                    activeIconLoads--;
                    if (icon != null && pendingWindowIcons.TryRemove(icon, out _))
                    {
                        if (!stopping && !entry.Button.IsDisposed && entry.View?.Icon.Window == instance)
                        {
                            entry.Item.SetWindowIcon(icon);
                            RefreshGroupIcon(entry);
                        }
                        else icon.Dispose();
                    }
                    StartIconLoads();
                });
            }
            catch (InvalidOperationException)
            {
                if (icon != null && pendingWindowIcons.TryRemove(icon, out _)) icon.Dispose();
            }
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    private void RemoveGroup(ApplicationGroupKey key)
    {
        var entry = groupEntries[key];
        groupEntries.Remove(key);
        toolTips.SetToolTip(entry.Button, null);
        entry.Button.ContextMenuStrip = null;
        entry.Menu.Dispose();
        entry.Button.Image?.Dispose();
        entry.Button.Image = null;
        entry.Item.Dispose();
        entry.Button.Dispose();
    }
}
