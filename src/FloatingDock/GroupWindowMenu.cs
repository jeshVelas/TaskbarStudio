using System.ComponentModel;
using WindowTracking;

namespace FloatingDock;

internal enum GroupWindowAction { Activate, Minimize, Restore }

// Built only while open. Commands capture a WindowInstance, never a row index.
internal sealed class GroupWindowMenu(BarButton owner, GroupBarItem item, Action synchronize,
    Action<WindowInstance, GroupWindowAction> execute) : ContextMenuStrip
{
    private sealed class WindowRow : ToolStripMenuItem
    {
        internal TrackedWindow? DisplayedWindow;
        internal int Ordinal;
    }

    private readonly Dictionary<WindowInstance, WindowRow> rows = [];
    private bool picker;
    private WindowInstance? single;

    internal void ShowPicker()
    {
        if (Visible) Close();
        picker = true;
        Show(owner, new Point(0, owner.Height));
        if (Visible && Items.Count > 0) Items[0].Select();
        else picker = false;
    }

    protected override void OnOpening(CancelEventArgs e)
    {
        synchronize();
        if (IsDisposed || owner.IsDisposed || item.Group.Count == 0 || (picker && item.Group.Count < 2))
        {
            e.Cancel = true;
            return;
        }
        ClearItems();
        AccessibleName = picker ? "Elegir ventana" : "Acciones de ventana";
        var area = Screen.FromControl(owner).WorkingArea;
        MaximumSize = new Size(Math.Min(area.Width, owner.LogicalToDeviceUnits(380)), area.Height);
        if (item.Group.Count == 1)
        {
            var window = item.Group.Windows.Single();
            single = window.Instance;
            AddActions(Items, window);
        }
        else UpdateRows();
        e.Cancel = false;
        base.OnOpening(e);
    }

    internal void RefreshOpenMenu()
    {
        if (!Visible) return;
        if (single.HasValue)
        {
            var window = item.Group.Windows.FirstOrDefault(w => w.Instance == single);
            if (item.Group.Count != 1 || window == null) Close();
            else SetActionStates(Items, window);
        }
        else if (item.Group.Count < 2) Close();
        else UpdateRows();
    }

    private void UpdateRows()
    {
        var live = item.Group.Windows.Select(w => w.Instance).ToHashSet();
        int removedSelection = -1;
        foreach (var removed in rows.Keys.Where(id => !live.Contains(id)).ToArray())
        {
            var old = rows[removed];
            if (old.Selected) removedSelection = Items.IndexOf(old);
            rows.Remove(removed);
            Items.Remove(old);
            old.Dispose();
        }
        int index = 0;
        foreach (var window in item.Group.Windows)
        {
            var instance = window.Instance;
            if (!rows.TryGetValue(instance, out var row))
            {
                row = new WindowRow();
                rows.Add(instance, row);
                Items.Insert(index, row);
                if (picker) row.Click += (_, _) => execute(instance, GroupWindowAction.Activate);
                else AddActions(row.DropDownItems, window);
            }
            else if (Items[index] != row)
            {
                Items.Remove(row);
                Items.Insert(index, row);
            }
            index++;
            if (ReferenceEquals(row.DisplayedWindow, window) && row.Ordinal == index) continue;
            row.DisplayedWindow = window;
            row.Ordinal = index;
            string title = GroupBarItem.WindowLabel(window);
            string state = (window.IsActive ? " · activa" : "") + (window.IsMinimized ? " · minimizada" : "");
            string prefix = $"{index}. ";
            string name = prefix + title + state;
            string label = DockForm.Ellipsize(title, Math.Max(1, MaximumSize.Width - owner.LogicalToDeviceUnits(76) -
                TextRenderer.MeasureText(prefix + state, Font).Width), Font);
            string caption = (prefix + label + state).Replace("&", "&&");
            if (row.Text != caption) row.Text = caption;
            row.AccessibleName = name;
            row.Checked = window.IsActive;
            if (!picker) SetActionStates(row.DropDownItems, window);
        }
        if (removedSelection >= 0 && Visible && Items.Count > 0)
            Items[Math.Min(removedSelection, Items.Count - 1)].Select();
    }

    private void AddActions(ToolStripItemCollection entries, TrackedWindow window)
    {
        var instance = window.Instance;
        entries.Add("Activar", null, (_, _) => execute(instance, GroupWindowAction.Activate));
        entries.Add("Minimizar", null, (_, _) => execute(instance, GroupWindowAction.Minimize));
        entries.Add("Restaurar", null, (_, _) => execute(instance, GroupWindowAction.Restore));
        SetActionStates(entries, window);
    }

    private static void SetActionStates(ToolStripItemCollection entries, TrackedWindow window)
    {
        entries[1].Available = !window.IsMinimized;
        entries[2].Available = window.IsMinimized;
    }

    protected override void OnClosed(ToolStripDropDownClosedEventArgs e)
    {
        base.OnClosed(e);
        picker = false;
        ClearItems();
    }

    private void ClearItems()
    {
        rows.Clear();
        single = null;
        while (Items.Count > 0) Items[Items.Count - 1].Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ClearItems();
        base.Dispose(disposing);
    }
}
