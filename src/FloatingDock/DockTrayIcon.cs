namespace FloatingDock;

// NotifyIcon owns a separate message window for the lifetime of this component.
internal sealed class DockTrayIcon : IDisposable
{
    private readonly Icon image = new(typeof(DockTrayIcon), "TaskbarStudio.ico");
    private readonly NotifyIcon notification;
    internal ContextMenuStrip Menu { get; } = new() { AccessibleName = "Taskbar Studio", ShowImageMargin = false,
        RenderMode = ToolStripRenderMode.System };

    internal DockTrayIcon(Action show, Action hide, Action exit, Func<bool> canHide)
    {
        var reveal = Add("Mostrar dock", show);
        var conceal = Add("Ocultar dock", hide);
        Add("Salir de Taskbar Studio", exit);
        Menu.Opening += (_, _) => conceal.Enabled = canHide();
        Menu.Opened += (_, _) => reveal.Select();
        notification = new NotifyIcon { Icon = image, Text = "Taskbar Studio", ContextMenuStrip = Menu, Visible = true };

        ToolStripMenuItem Add(string label, Action action)
        {
            var item = new ToolStripMenuItem(label) { AccessibleName = label };
            item.Click += (_, _) => action();
            Menu.Items.Add(item);
            return item;
        }
    }

    public void Dispose()
    {
        notification.Visible = false;
        notification.ContextMenuStrip = null;
        notification.Dispose();
        Menu.Dispose();
        image.Dispose();
    }
}

internal sealed partial class DockForm
{
    internal DockTrayIcon? TrayIcon { get; private set; }
    private string? hiddenAppBarMonitor;
    private bool TrayCommandsAvailable => Enabled && !OwnedForms.Any(form => form.Modal && form.Visible);

    private void ApplyTrayPreference(bool enabled)
    {
        if (enabled)
        {
            if (TrayIcon != null) return;
            TrayIcon = new DockTrayIcon(ShowFromTray, HideToTray, Close, () => Visible && TrayCommandsAvailable);
            TrayIcon.Menu.Opening += (_, _) => CloseNetworkAndAudio();
        }
        else if (TrayIcon != null)
        {
            if (!Visible) ShowFromTray();
            TrayIcon.Dispose();
            TrayIcon = null;
        }
    }

    private void HideToTray()
    {
        if (TrayIcon is null || !Visible || !TrayCommandsAvailable || stopping || appBarTransition) return;
        if (appBarRegistered)
        {
            var screen = Screen.FromHandle(Handle);
            SetAppBarMode(false);
            if (appBarRegistered) return; // A failed REMOVE leaves the window visible and retryable.
            hiddenAppBarMonitor = screen.DeviceName;
        }
        calendar?.Close();
        CloseNetworkAndAudio();
        searchForm?.Close();
        settingsMenu.Close();
        systemMenu.Close();
        foreach (var entry in groupEntries.Values) entry.Menu.Close();
        Hide();
    }

    private void ShowFromTray()
    {
        if (stopping || Disposing || IsDisposed) return;
        if (!TrayCommandsAvailable)
        {
            (Application.OpenForms.Cast<Form>().LastOrDefault(f => f.Modal && f.Visible))?.Activate();
            return;
        }
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (!Visible)
        {
            Show();
            FitToArea(Screen.FromControl(this).WorkingArea);
            PositionDock();
            if (hiddenAppBarMonitor is {} previous)
            {
                hiddenAppBarMonitor = null;
                var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == previous)
                    ?? Screen.FromControl(this);
                SetAppBarMode(true, screen.Bounds);
            }
        }
        Activate();
        ActiveControl?.Focus();
    }
}
