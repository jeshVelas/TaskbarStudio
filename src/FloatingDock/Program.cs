using Personalization;
using ApplicationGrouping;
using WindowTracking;
using WindowActions;
using AppBarSupport;

namespace FloatingDock;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Application.Run(new DockForm(args.Contains("--load-test"), new ThemeCatalog(appData), new ProfileStore(appData)));
    }
}

internal sealed partial class DockForm : Form
{
    private const int AppBarCallbackMessage = 0x8000 + 0x5B;
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);
    private static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private static DockCapsule CreateZone(string name) => new(name);
    private readonly List<(IBarItem Item, BarButton Button)> launchers = [];
    private readonly IReadOnlyList<IBarItem> catalog;
    private readonly TableLayoutPanel dockLayout = new() { Name = "dock-layout", Dock = DockStyle.Fill,
        Margin = Padding.Empty, Padding = Padding.Empty, CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
        ColumnCount = 3, RowCount = 1, GrowStyle = TableLayoutPanelGrowStyle.FixedSize };
    private readonly DockCapsule searchZone = CreateZone("search-zone");
    private readonly DockCapsule row = CreateZone("application-zone");
    private readonly DockCapsule systemZone = CreateZone("system-zone");
    private readonly BarButton searchButton = new() { Name = "document-search", AccessibleName = "Buscar en Windows",
        TextImageRelation = TextImageRelation.ImageAboveText };
    private readonly DocumentSearch documentSearch;
    private DocumentSearchForm? searchForm;
    private readonly Panel windowSeparator = new() { Name = "open-windows-divider", Visible = false, TabStop = false };
    private readonly Panel systemSeparator = new() { Name = "system-divider", TabStop = false };
    private readonly Label windowHeader = new() { Text = "Abiertas", Visible = false,
        AutoSize = true, AccessibleName = "Ventanas abiertas" };
    private readonly Label grip = new() { Text = "⠿", TextAlign = ContentAlignment.MiddleCenter,
        Cursor = Cursors.SizeAll, AccessibleName = "Mover barra", AccessibleRole = AccessibleRole.Grip };
    private readonly ContextMenuStrip settingsMenu = new();
    private readonly ToolStripMenuItem positioningMenu = new("Modo de barra");
    private readonly ToolStripMenuItem floatingModeItem = new("Modo flotante");
    private readonly ToolStripMenuItem appBarModeItem = new("AppBar experimental (borde izquierdo)");
    private readonly ToolStripMenuItem appBarStatusItem = new("AppBar: no registrada") { Enabled = false };
    private readonly ToolStripMenuItem centerItem = new("Centrar abajo");
    private readonly ThemeCatalog themes;
    private readonly ProfileStore profiles;
    private readonly IconRenderer icons;
    private readonly WindowTracker windowTracker;
    internal ApplicationGroups ApplicationGroups { get; }
    private readonly IWindowActionService windowActions;
    private readonly IAppBarPlatform appBarPlatform;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<WindowInstance, byte> actionsInFlight = new();
    private readonly CancellationTokenSource backgroundWork = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Bitmap, byte> pendingWindowIcons = new();
    private readonly object iconGate = new();
    private int renderedSize;
    private readonly ToolTip toolTips = StudioStyle.CreateToolTip();
    private Profile profile;
    private Theme theme;
    private StudioStyle styleSheet;
    private bool repositionPending;
    private bool manuallyPositioned;
    private Point? dragOffset;
    private volatile bool stopping;
    private int activeIconLoads;
    private AppBarRegistration? appBar;
    private bool appBarRegistered;
    private bool appBarTransition;
    private bool appBarPositioning;
    private bool appBarRepositionPending;
    private Point floatingReturnLocation;
    private bool floatingReturnWasManual;
    private bool keyboardNavigationMode;
    internal bool KeyboardNavigationMode => keyboardNavigationMode;
    internal Color FocusIndicatorColor => styleSheet.FocusIndicator;

    public DockForm(bool loadTest, ThemeCatalog themes, ProfileStore profiles, IReadOnlyList<IBarItem>? items = null,
        WindowTracker? windowTracker = null, IWindowActionService? windowActions = null, IAppBarPlatform? appBarPlatform = null,
        ISearchPlatform? searchPlatform = null, LocalClock? clockSource = null, WindowsSettings? windowsSettings = null,
        Func<Action, IAudioEndpoint>? connectAudio = null, Func<ConnectionSession>? startConnections = null,
        IPowerPlatform? powerPlatform = null)
    {
        this.themes = themes;
        this.profiles = profiles;
        this.windowTracker = windowTracker ?? new WindowTracker();
        this.windowActions = windowActions ?? new WindowActionService();
        this.appBarPlatform = appBarPlatform ?? new Win32AppBarPlatform();
        documentSearch = new DocumentSearch(searchPlatform ?? new WindowsSearchPlatform());
        this.windowsSettings = windowsSettings ?? new WindowsSettings();
        this.startConnections = startConnections ?? (() => new ConnectionSession());
        this.connectAudio = connectAudio ?? (signal => new CoreAudio(signal));
        powerMonitor = new PowerMonitor(powerPlatform ?? new Win32PowerPlatform());
        clock = new MinuteClock(clockSource ?? new LocalClock());
        clock.Changed += RenderClock;
        icons = new IconRenderer(profiles.Icons);
        profile = profiles.LoadActive(out bool showTrayIcon);
        theme = themes.Resolve(profile);
        styleSheet = StudioStyle.From(theme);
        Font = StudioStyle.BodyFont;
        Text = "Taskbar Studio · Dock";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        MaximizeBox = false;
        DoubleBuffered = true;
        row.AutoScroll = true;
        row.WrapContents = true;
        dockLayout.Controls.Add(searchZone);
        dockLayout.Controls.Add(row);
        dockLayout.Controls.Add(systemZone);
        Controls.Add(dockLayout);
        InitializeCapsuleRegion();
        searchZone.Controls.Add(searchButton);
        searchZone.Controls.Add(grip);
        toolTips.SetToolTip(grip, "Arrastre para mover la barra · Alt + flechas");
        grip.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            dragOffset = PointToClient(grip.PointToScreen(e.Location));
            grip.Capture = true;
        };
        grip.MouseMove += (_, e) =>
        {
            if (dragOffset is not Point offset || !grip.Capture) return;
            var cursor = grip.PointToScreen(e.Location);
            MoveBar(cursor - (Size)offset, Screen.FromPoint(cursor).WorkingArea);
        };
        grip.MouseUp += (_, _) => grip.Capture = false;
        grip.MouseCaptureChanged += (_, _) => { if (!grip.Capture) dragOffset = null; };
        grip.Text = string.Empty;
        grip.Paint += (_, e) => DrawMoveGrip(e.Graphics, grip.ClientRectangle, styleSheet.Divider, appBarRegistered);
        items ??= LauncherItem.BuiltIns;
        catalog = items;
        ApplicationGroups = new(loadTest ? [] : items.OfType<IGroupLauncher>());
        ApplicationGroups.SetProfile(profile, theme);
        int count = loadTest && items.Count > 0 ? 20 : items.Count;
        for (int index = 0; index < count; index++)
        {
            var item = items[index % items.Count];
            if (!loadTest && item is IGroupLauncher) continue;
            var button = new BarButton { Name = item.Id, TabIndex = index,
                TextImageRelation = TextImageRelation.ImageAboveText, AccessibleName = item.Label };
            button.Click += (_, _) => ActivateItem(item);
            toolTips.SetToolTip(button, item.Label);
            launchers.Add((item, button));
            row.Controls.Add(button);
            if (loadTest && (index + 1) % 5 == 0) row.SetFlowBreak(button, true);
        }
        row.Controls.Add(windowSeparator);
        row.Controls.Add(windowHeader);
        systemZone.Controls.Add(systemSeparator);
        AddAudio();
        AddConnections();
        AddBattery();
        AddSystemSettings();
        systemZone.Controls.Add(clockButton);
        clockButton.Paint += (_, e) =>
        {
            if (appBarRegistered) DrawAppBarClock(e.Graphics, clockButton.ClientRectangle, clockButton.Font, styleSheet.Text, clock.Face);
            else DrawFloatingClock(e.Graphics, clockButton.ClientRectangle, clockButton.Font, styleSheet.Text,
                clock.Face, clockButton.Image?.Width ?? 0);
        };
        clockButton.Click += (_, _) => ToggleCalendar();
        LocationChanged += (_, _) => calendar?.Place(clockButton, appBarRegistered);
        clockButton.LocationChanged += (_, _) => calendar?.Place(clockButton, appBarRegistered);
        searchButton.SetActionDescription("Escribir una búsqueda", "Buscar elementos indexados en Windows Search.");
        toolTips.SetToolTip(searchButton, searchButton.AccessibleDescription);
        searchButton.Click += (_, _) =>
        {
            CloseNetworkAndAudio();
            if (searchForm is null || searchForm.IsDisposed)
            {
                searchForm = new DocumentSearchForm(documentSearch);
                searchForm.FormClosed += (_, _) => searchForm = null;
                searchForm.SetColors(BackColor, searchButton.BackColor, searchButton.ForeColor);
                searchForm.Show(this);
            }
            else searchForm.Activate();
        };
        AcceptButton = null;
        var settings = settingsMenu.Items.Add("Configurar perfiles y tema…", null, (_, _) => ConfigureTheme());
        ((ToolStripMenuItem)settings).ShortcutKeyDisplayString = "Ctrl+,";
        centerItem.Click += (_, _) => { manuallyPositioned = false; PositionDock(); };
        settingsMenu.Items.Add(centerItem);
        floatingModeItem.Click += (_, _) => SetAppBarMode(false);
        appBarModeItem.Click += (_, _) => SetAppBarMode(true);
        positioningMenu.DropDownItems.AddRange([floatingModeItem, appBarModeItem]);
        settingsMenu.Items.Add(new ToolStripSeparator());
        settingsMenu.Items.Add(positioningMenu);
        settingsMenu.Items.Add(appBarStatusItem);
        settingsMenu.Items.Add(new ToolStripMenuItem("Inicio no disponible desde el dock · pulsa la tecla Windows") { Enabled = false });
        settingsMenu.Items.Add("Cerrar", null, (_, _) => Close());
        ContextMenuStrip = settingsMenu;
        ApplyAppBarMenuState();
        Load += async (_, _) =>
        {
            bool pending = VisualCatalog.Current == null;
            ApplyTheme();
            if (!pending) return;
            await VisualCatalog.Loading;
            if (stopping || Disposing || IsDisposed) return;
            RefreshDockArtwork();
            renderedSize = 0;
            RefreshIcons();
            foreach (var entry in groupEntries.Values.Where(e => e.View?.Icon.BuiltIn == DockIcon.Explorer))
                RefreshGroupIcon(entry);
        };
        this.windowTracker.Changed += OnTrackedWindowsChanged;
        this.windowTracker.TrackingError += OnTrackingError;
        FormClosing += OnDockFormClosing;
        SynchronizeGroups(true);
        ActiveControl = row.Controls.OfType<BarButton>().FirstOrDefault(b => b.Visible) ?? searchButton;
        Shown += (_, _) => { ApplyTrayPreference(showTrayIcon); PositionDock(); clock.Synchronize(); ObserveAudio(); this.windowTracker.Start(); };
        DpiChanged += (_, _) => { BeginInvoke(ApplyTheme); if (appBarRegistered) QueueAppBarReposition(); };
        Deactivate += (_, _) => SetKeyboardNavigationMode(false);
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        capsuleGeometry = null;
        UpdateCapsuleRegion();
        if (powerMonitor?.Started == true) powerMonitor.Attach(Handle);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var direction = keyData & Keys.KeyCode;
        bool unmodified = (keyData & Keys.Modifiers) == Keys.None;
        if (direction == Keys.Tab) SetKeyboardNavigationMode(true);
        bool horizontalArrow = direction is Keys.Left or Keys.Right;
        bool verticalArrow = direction is Keys.Up or Keys.Down;
        if (unmodified && (horizontalArrow || verticalArrow)) SetKeyboardNavigationMode(true);
        bool advances = appBarRegistered ? direction == Keys.Down : direction == Keys.Right;
        bool reverses = appBarRegistered ? direction == Keys.Up : direction == Keys.Left;
        if ((appBarRegistered ? verticalArrow : horizontalArrow) && (advances || reverses) &&
            FocusedDockButton() is { } current)
        {
            var buttons = DockButtons().Where(button => button.Visible && button.Enabled && button.TabStop && button.CanSelect).ToArray();
            int index = Array.IndexOf(buttons, current);
            if (index >= 0 && buttons.Length > 1)
            {
                int target = (index + (advances ? 1 : -1) + buttons.Length) % buttons.Length;
                buttons[target].Focus();
                return true;
            }
        }
        if (keyData == Keys.Escape) { Close(); return true; }
        if (keyData == (Keys.Shift | Keys.F10) && ActiveControl is BarButton { Tag: GroupBarItem } button)
        {
            var menu = button.ContextMenuStrip ?? settingsMenu;
            menu.Show(button, new Point(0, button.Height));
            if (menu.Visible) menu.Items.Cast<ToolStripItem>().FirstOrDefault(i => i.Available && i.Enabled)?.Select();
            return true;
        }
        if (keyData == (Keys.Control | Keys.Oemcomma)) { ConfigureTheme(); return true; }
        if ((keyData & Keys.Modifiers) == Keys.Alt)
        {
            if (appBarRegistered) return true;
            int step = LogicalToDeviceUnits(12);
            var delta = (keyData & Keys.KeyCode) switch {
                Keys.Left => new Size(-step, 0), Keys.Right => new Size(step, 0),
                Keys.Up => new Size(0, -step), Keys.Down => new Size(0, step), _ => Size.Empty
            };
            if (!delta.IsEmpty)
            {
                MoveBar(Location + delta, Screen.FromControl(this).WorkingArea);
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if ((keyData & Keys.KeyCode) == Keys.Tab) SetKeyboardNavigationMode(true);
        return base.ProcessDialogKey(keyData);
    }

    internal void SetKeyboardNavigationMode(bool enabled)
    {
        if (keyboardNavigationMode == enabled) return;
        keyboardNavigationMode = enabled;
        var focused = FocusedDockButton();
        focused?.Invalidate();
        // Mouse modality must remove a stale cue before hover/tooltip painting continues.
        if (!enabled) focused?.Update();
    }

    private BarButton? FocusedDockButton() => DockButtons().FirstOrDefault(button => button.Focused);

    private IEnumerable<BarButton> DockButtons()
    {
        IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (var nested in Descendants(child)) yield return nested;
            }
        }
        return Descendants(this).OfType<BarButton>();
    }

    private void SetAppBarMode(bool enabled, Rectangle? monitorBounds = null)
    {
        if (appBarTransition || enabled == appBarRegistered) return;
        SetKeyboardNavigationMode(false);
        CloseNetworkAndAudio();
        calendar?.Close();
        appBarTransition = true;
        try
        {
            if (enabled)
            {
                floatingReturnLocation = Location;
                floatingReturnWasManual = manuallyPositioned;
                appBar = new AppBarRegistration(appBarPlatform, Handle, AppBarEdge.Left, LogicalToDeviceUnits(72));
                bool started;
                try { started = appBar.Start(AppBarCallbackMessage, monitorBounds ?? Screen.FromHandle(Handle).Bounds); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
                {
                    started = false;
                    appBarStatusItem.Text = $"AppBar: error ({ex.GetType().Name}); revise retirada";
                }

                appBarRegistered = appBar.IsRegistered;
                if (started)
                {
                    ApplyNegotiatedAppBarBounds();
                    ApplyAppBarMenuState();
                    ApplyTheme();
                    appBarStatusItem.Text = $"AppBar registrada: {appBar.ActualBounds.Width}×{appBar.ActualBounds.Height}px";
                }
                else if (!appBarRegistered)
                {
                    appBar.Dispose();
                    appBar = null;
                    manuallyPositioned = floatingReturnWasManual;
                    Location = floatingReturnLocation;
                    ApplyAppBarMenuState();
                    ApplyTheme();
                    appBarStatusItem.Text = "AppBar no disponible; se conserva el modo flotante.";
                }
                else
                {
                    // Setup failed and the Shell did not confirm rollback; retain the lease so the user can retry REMOVE.
                    ApplyAppBarMenuState();
                    appBarStatusItem.Text = "Registro retenido tras fallo de posición; use Modo flotante para reintentar retirada.";
                }
            }
            else if (TryRemoveAppBar())
            {
                manuallyPositioned = floatingReturnWasManual;
                Location = floatingReturnLocation;
                ApplyAppBarMenuState();
                if (!IsDisposed && !Disposing) ApplyTheme();
            }
            else
            {
                ApplyAppBarMenuState();
                appBarStatusItem.Text = "ABM_REMOVE falló; AppBar sigue registrada. Reintente Modo flotante.";
                if (Visible) toolTips.Show(appBarStatusItem.Text, this, 2500);
            }
        }
        finally { appBarTransition = false; }
    }

    private bool TryRemoveAppBar()
    {
        if (appBar is null) { appBarRegistered = false; return true; }
        try
        {
            if (!appBar.Stop()) return false;
            appBar.Dispose();
            appBar = null;
            appBarRegistered = false;
            appBarStatusItem.Text = "AppBar retirada; modo flotante activo.";
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or DllNotFoundException or EntryPointNotFoundException)
        {
            appBarRegistered = appBar?.IsRegistered ?? false;
            appBarStatusItem.Text = $"No se confirmó ABM_REMOVE ({ex.GetType().Name}).";
            return false;
        }
    }

    private void ApplyAppBarMenuState()
    {
        floatingModeItem.Checked = !appBarRegistered;
        appBarModeItem.Checked = appBarRegistered;
        appBarModeItem.Enabled = !appBarRegistered;
        floatingModeItem.Enabled = appBarRegistered;
        centerItem.Enabled = !appBarRegistered;
        appBarStatusItem.Text = appBarRegistered ? "AppBar: registrada" : "AppBar: no registrada";
    }

    private void ApplyNegotiatedAppBarBounds()
    {
        if (appBar is null || appBar.ActualBounds.IsEmpty || Bounds == appBar.ActualBounds) return;
        appBarPositioning = true;
        try { Bounds = appBar.ActualBounds; }
        finally { appBarPositioning = false; }
    }

    internal bool IsAppBarRegistered => appBarRegistered;
    internal string AppBarStatus => appBarStatusItem.Text ?? string.Empty;
    internal FlowDirection DockFlowDirection => row.FlowDirection;
    internal void SelectAppBarMode(bool enabled) => SetAppBarMode(enabled);

    private void ConfigureTheme()
    {
        CloseNetworkAndAudio();
        try
        {
            var draft = profiles.BeginEdit();
            using var dialog = new ThemeSettings(themes.Available(), draft, profiles.Icons, () =>
            {
                var selectedTheme = themes.Load(draft.Selected.ThemeId);
                profiles.Apply(draft);
                profile = draft.Selected;
                theme = selectedTheme;
                ApplicationGroups.SetProfile(profile, theme);
                icons.Clear();
                renderedSize = 0;
            });
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                ApplyTrayPreference(draft.ShowTrayIcon);
                ApplyTheme();
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, ex.Message, "No se pudo abrir la configuración");
        }
    }

    private void ApplyTheme()
    {
        if (Disposing || IsDisposed) return;
        CloseNetworkAndAudio();
        if (systemMenu.Visible) systemMenu.Close();
        calendar?.Close();
        foreach (var entry in groupEntries.Values)
            if (entry.Menu.Visible) entry.Menu.Close();

        styleSheet = StudioStyle.From(theme);
        var layout = theme.Layout;
        SuspendLayout();
        dockLayout.SuspendLayout();
        searchZone.SuspendLayout();
        row.SuspendLayout();
        systemZone.SuspendLayout();
        searchZone.FlowDirection = systemZone.FlowDirection = row.FlowDirection =
            appBarRegistered ? FlowDirection.TopDown : FlowDirection.LeftToRight;
        searchZone.WrapContents = systemZone.WrapContents = row.WrapContents = false;
        searchZone.AutoScroll = systemZone.AutoScroll = false;
        row.AutoScroll = true;
        BackColor = styleSheet.Background;
        dockLayout.BackColor = BackColor;
        dockLayout.Padding = new Padding(LogicalToDeviceUnits(appBarRegistered ? 2 :
            layout.Padding + StudioStyle.DockOuterPadding));

        int gap = LogicalToDeviceUnits(StudioStyle.DockItemGap);
        var margin = StudioStyle.Margin(gap);
        int capsuleGap = LogicalToDeviceUnits(StudioStyle.CapsuleGap);
        var capsuleMargin = new Padding(capsuleGap / 2);
        var capsulePadding = new Padding(LogicalToDeviceUnits(StudioStyle.CapsulePadding));
        var capsuleEdge = styleSheet.HighContrast ? styleSheet.Divider : styleSheet.Edge(styleSheet.Surface);
        foreach (var capsule in new[] { searchZone, row, systemZone })
            capsule.ApplyCapsuleStyle(styleSheet.Surface, capsuleEdge,
                LogicalToDeviceUnits(StudioStyle.CapsuleCornerRadius), LogicalToDeviceUnits(1),
                capsulePadding, capsuleMargin);
        int height = TileHeight();
        int tileWidth = LogicalToDeviceUnits(StudioStyle.CompactButtonWidth);
        int controlWidth = appBarRegistered ? AppBarControlWidth(margin) : tileWidth;
        var surface = styleSheet.Surface;
        var ink = styleSheet.Text;

        grip.Size = appBarRegistered
            ? new Size(controlWidth, LogicalToDeviceUnits(20))
            : new Size(LogicalToDeviceUnits(18), height);
        grip.Margin = margin;
        grip.Cursor = appBarRegistered ? Cursors.Default : Cursors.SizeAll;
        grip.ForeColor = styleSheet.HighContrast ? ink : BarAppearance.Mix(styleSheet.Surface, ink, 62);
        toolTips.SetToolTip(grip, appBarRegistered ? "AppBar; cambia a modo flotante para mover" : "Arrastra para mover la barra · Alt + flechas");

        foreach (var (item, button) in launchers)
        {
            button.Visible = item.IsVisible(profile);
            button.Text = string.Empty;
            SizeApplicationButton(button, margin);
            styleSheet.Apply(button, styleSheet.Surface, margin);
        }
        windowHeader.ForeColor = ink;
        windowHeader.Margin = Padding.Empty;
        windowHeader.Visible = false;

        systemButton.Size = audioButton.Size = connectionsButton.Size = searchButton.Size =
            new Size(controlWidth, height);
        batteryButton.Size = new Size(controlWidth, height);
        foreach (var button in new[] { systemButton, audioButton, connectionsButton, searchButton, batteryButton })
        {
            button.Text = string.Empty;
            button.TextImageRelation = TextImageRelation.Overlay;
            button.ImageAlign = ContentAlignment.MiddleCenter;
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.Padding = Padding.Empty;
            styleSheet.Apply(button, surface, margin);
        }
        clockButton.Size = new Size(appBarRegistered ? controlWidth : LogicalToDeviceUnits(StudioStyle.ClockButtonWidth),
            appBarRegistered ? Math.Max(height, Font.Height * 2 + LogicalToDeviceUnits(8)) : height);
        clockButton.TextImageRelation = TextImageRelation.Overlay;
        clockButton.ImageAlign = ContentAlignment.MiddleLeft;
        clockButton.TextAlign = ContentAlignment.MiddleCenter;
        clockButton.Padding = new Padding(LogicalToDeviceUnits(3));
        styleSheet.Apply(clockButton, surface, margin);

        systemMenu.BackColor = surface;
        systemMenu.ForeColor = ink;
        searchButton.TextImageRelation = TextImageRelation.Overlay;
        toolTips.SetToolTip(searchButton, "Buscar en Windows");
        toolTips.SetToolTip(systemButton, "Configuración de Windows");
        StyleDivider(windowSeparator, height, margin);
        StyleSystemSeparator(height, margin);
        OrderSystemControls();
        ConfigureZoneLayout();
        SynchronizeGroups(true);
        UpdateTabOrder();

        searchZone.ResumeLayout(false);
        row.ResumeLayout(false);
        systemZone.ResumeLayout(false);
        dockLayout.ResumeLayout(true);
        ResumeLayout(false);
        FitToArea(Screen.FromControl(this).WorkingArea);
        PositionDock();
        RefreshDockArtwork();
        searchForm?.SetColors(BackColor, surface, ink);
        RefreshIcons();
        foreach (var entry in groupEntries.Values) RefreshGroupIcon(entry);
    }

    private void ConfigureZoneLayout()
    {
        dockLayout.Controls.Clear();
        dockLayout.ColumnStyles.Clear();
        dockLayout.RowStyles.Clear();
        if (appBarRegistered)
        {
            dockLayout.ColumnCount = 1;
            dockLayout.RowCount = 3;
            dockLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            dockLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dockLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            dockLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dockLayout.Controls.Add(searchZone, 0, 0);
            dockLayout.Controls.Add(row, 0, 1);
            dockLayout.Controls.Add(systemZone, 0, 2);
            searchZone.AutoSize = systemZone.AutoSize = true;
            searchZone.AutoSizeMode = systemZone.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            return;
        }

        dockLayout.ColumnCount = 3;
        dockLayout.RowCount = 1;
        dockLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        dockLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        dockLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        dockLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        searchZone.AutoSize = systemZone.AutoSize = false;
        dockLayout.Controls.Add(searchZone, 0, 0);
        dockLayout.Controls.Add(row, 1, 0);
        dockLayout.Controls.Add(systemZone, 2, 0);
    }

    private void OrderSystemControls()
    {
        Control[] order = [connectionsButton, audioButton, batteryButton, systemSeparator, systemButton, clockButton];
        for (int index = 0; index < order.Length; index++)
            if (systemZone.Controls.GetChildIndex(order[index]) != index)
                systemZone.Controls.SetChildIndex(order[index], index);
    }

    private bool LayoutVisible(Control control)
    {
        if (control == batteryButton) return batteryVisible;
        if (control == windowHeader) return false;
        if (control == windowSeparator) return groupEntries.Values.Any(entry => !entry.Item.Group.IsPinned);
        var launcher = launchers.FirstOrDefault(entry => ReferenceEquals(entry.Button, control));
        return launcher.Button == null || launcher.Item.IsVisible(profile);
    }

    private Size MeasureZone(FlowLayoutPanel zone, int mainLimit = int.MaxValue)
    {
        bool horizontal = zone.FlowDirection is FlowDirection.LeftToRight or FlowDirection.RightToLeft;
        int mainPadding = horizontal ? zone.Padding.Horizontal : zone.Padding.Vertical;
        int crossPadding = horizontal ? zone.Padding.Vertical : zone.Padding.Horizontal;
        int mainMargin = horizontal ? zone.Margin.Horizontal : zone.Margin.Vertical;
        int crossMargin = horizontal ? zone.Margin.Vertical : zone.Margin.Horizontal;
        int contentLimit = Math.Max(1, mainLimit - mainMargin);
        int main = mainPadding, lineCross = 0, maxMain = mainPadding, totalCross = 0;
        foreach (Control control in zone.Controls)
        {
            if (!LayoutVisible(control)) continue;
            int itemMain = (horizontal ? control.Width + control.Margin.Horizontal : control.Height + control.Margin.Vertical);
            int itemCross = (horizontal ? control.Height + control.Margin.Vertical : control.Width + control.Margin.Horizontal);
            bool forcedBreak = zone.GetFlowBreak(control);
            if (zone.WrapContents && main > mainPadding && (forcedBreak || main + itemMain > contentLimit))
            {
                maxMain = Math.Max(maxMain, main);
                totalCross += lineCross;
                main = mainPadding;
                lineCross = 0;
            }
            main += itemMain;
            lineCross = Math.Max(lineCross, itemCross);
        }
        maxMain = Math.Max(maxMain, main);
        totalCross += lineCross;
        return horizontal
            ? new Size(maxMain + mainMargin, totalCross + crossPadding + crossMargin)
            : new Size(lineCross + crossPadding + crossMargin, maxMain + mainMargin);
    }

    private void FitToArea(Rectangle area)
    {
        if (appBarRegistered && appBar is not null && !appBar.ActualBounds.IsEmpty)
        {
            ClientSize = appBar.ActualBounds.Size;
            dockLayout.PerformLayout();
            return;
        }

        int widthLimit = Math.Min(area.Width, LogicalToDeviceUnits(900));
        int heightLimit = Math.Min(area.Height, LogicalToDeviceUnits(260));
        var search = MeasureZone(searchZone);
        var system = MeasureZone(systemZone);
        int appPreferredWidth = Math.Max(LogicalToDeviceUnits(StudioStyle.CompactButtonWidth), MeasureZone(row).Width);
        int availableAppWidth = Math.Max(1, widthLimit - dockLayout.Padding.Horizontal - search.Width - system.Width);
        int appWidth = Math.Min(appPreferredWidth, availableAppWidth);
        var app = MeasureZone(row, appWidth);
        int contentHeight = Math.Max(search.Height, Math.Max(system.Height, app.Height));
        int clientWidth = dockLayout.Padding.Horizontal + search.Width + appWidth + system.Width;
        int clientHeight = dockLayout.Padding.Vertical + contentHeight;

        dockLayout.ColumnStyles.Clear();
        dockLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, search.Width));
        dockLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, appWidth));
        dockLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, system.Width));
        dockLayout.RowStyles.Clear();
        dockLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        ClientSize = new Size(Math.Min(widthLimit, clientWidth), Math.Min(heightLimit, clientHeight));
        dockLayout.PerformLayout();
    }
    private int TileHeight() => Math.Max(LogicalToDeviceUnits(Math.Min(theme.Layout.IconSize, StudioStyle.CompactIconSize) +
        2 * StudioStyle.TilePadding),
        Font.Height * 2 + LogicalToDeviceUnits(8));

    private void SizeApplicationButton(BarButton button, Padding margin)
    {
        int width = appBarRegistered ? AppBarControlWidth(margin) : LogicalToDeviceUnits(StudioStyle.CompactButtonWidth);
        button.MinimumSize = button.Size = new Size(width, TileHeight());
        button.MaximumSize = Size.Empty;
        button.Padding = Padding.Empty;
        button.ImageAlign = ContentAlignment.MiddleCenter;
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.TextImageRelation = TextImageRelation.Overlay;
    }

    private void StyleDivider(Panel divider, int height, Padding margin)
    {
        int inset = LogicalToDeviceUnits(StudioStyle.TilePadding);
        int line = LogicalToDeviceUnits(1);
        divider.BackColor = styleSheet.HighContrast ? styleSheet.Divider : styleSheet.Edge(styleSheet.Surface);
        divider.Margin = appBarRegistered ? new Padding(0, inset, 0, inset)
            : new Padding(inset, 0, inset, 0);
        divider.Size = appBarRegistered ? new Size(AppBarControlWidth(divider.Margin), line)
            : new Size(line, height - 2 * inset);
    }

    private void StyleSystemSeparator(int height, Padding margin)
    {
        systemSeparator.BackColor = styleSheet.HighContrast ? styleSheet.Divider : styleSheet.Edge(styleSheet.Surface);
        systemSeparator.Margin = appBarRegistered ? new Padding(0, margin.Top, 0, margin.Bottom)
            : new Padding(margin.Left, 0, margin.Right, 0);
        systemSeparator.Size = appBarRegistered
            ? new Size(AppBarControlWidth(systemSeparator.Margin), LogicalToDeviceUnits(1))
            : new Size(LogicalToDeviceUnits(1), height - LogicalToDeviceUnits(8));
    }

    private void RefreshDockArtwork()
    {
        var catalog = VisualCatalog.Current;
        int searchSize = ArtworkSize(searchButton);
        searchButton.ReplaceImage(catalog?.Render(DockArtwork.Search, searchSize, styleSheet.Artwork)
            ?? CreateSearchIcon(searchSize, styleSheet.Text));
        systemButton.ReplaceImage(catalog?.Render(DockArtwork.Settings, ArtworkSize(systemButton), styleSheet.Artwork));
        systemButton.Text = systemButton.Image == null ? "⚙" : "";
        connectionsButton.ReplaceImage(catalog?.Render(DockArtwork.Wifi, ArtworkSize(connectionsButton), styleSheet.Artwork));
        connectionsButton.Text = connectionsButton.Image == null ? "🌐" : "";
        RefreshAudioArtwork();
        clockButton.ReplaceImage(appBarRegistered ? null : catalog?.Render(DockArtwork.Calendar,
            LogicalToDeviceUnits(StudioStyle.CalendarIconSize), styleSheet.Artwork));
        RenderClock();
    }

    private int ArtworkSize(BarButton button) => Math.Max(1, Math.Min(LogicalToDeviceUnits(appBarRegistered
            ? StudioStyle.AppBarIconSize : StudioStyle.CompactIconSize),
        Math.Min(button.Width, button.Height) - LogicalToDeviceUnits(StudioStyle.TilePadding)));

    private static Bitmap CreateSearchIcon(int size, Color ink)
    {
        var icon = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(icon);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.ScaleTransform(size / 24f, size / 24f);
        using var pen = new Pen(ink, 2);
        graphics.DrawEllipse(pen, 3, 3, 13, 13);
        graphics.DrawLine(pen, 14, 14, 21, 21);
        return icon;
    }

    private static void DrawMoveGrip(Graphics graphics, Rectangle bounds, Color ink, bool vertical)
    {
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(ink);
        float scale = graphics.DpiX / 96f;
        float diameter = Math.Max(1.5f, 2f * scale);
        float gap = 4.2f * scale;
        int columns = vertical ? 3 : 2;
        int rows = vertical ? 2 : 3;
        float width = (columns - 1) * gap + diameter;
        float height = (rows - 1) * gap + diameter;
        float left = bounds.Left + (bounds.Width - width) / 2;
        float top = bounds.Top + (bounds.Height - height) / 2;
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < columns; x++)
            graphics.FillEllipse(brush, left + x * gap, top + y * gap, diameter, diameter);
    }

    private int AppBarControlWidth(Padding margin) => Math.Max(1,
        ClientSize.Width - dockLayout.Padding.Horizontal - LogicalToDeviceUnits(StudioStyle.CapsuleGap) -
        LogicalToDeviceUnits(StudioStyle.CapsulePadding * 2) - margin.Horizontal);

    private void ActivateItem(IBarItem item)
    {
        try { item.Activate(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, ex.Message, "No se pudo abrir el acceso");
        }
    }

    private void RefreshIcons()
    {
        int size = LogicalToDeviceUnits(theme.Layout.IconSize);
        foreach (var (item, button) in launchers)
        {
            int target = ArtworkSize(button);
            if (renderedSize != size || button.Image?.Width != target)
                button.ReplaceImage(item.CreateIcon(icons, profile, theme, target));
        }
        renderedSize = size;
    }

    private void OnTrackedWindowsChanged(object? sender, WindowChange change)
    {
        if (stopping || IsDisposed || Disposing || !IsHandleCreated) return;
        if (Interlocked.Exchange(ref groupUpdatePosted, 1) != 0) return;
        try { BeginInvoke(() => { Interlocked.Exchange(ref groupUpdatePosted, 0); SynchronizeLatest(); }); }
        catch (InvalidOperationException) { Interlocked.Exchange(ref groupUpdatePosted, 0); }
    }

    private void OnTrackingError(object? sender, Exception error)
    {
        // Avoid retaining or logging user window titles. The tracker continues to reconcile later.
        System.Diagnostics.Debug.WriteLine($"Window tracking error: {error.GetType().Name}");
    }

    private void QueueWindowAction(ApplicationGroupKey groupKey, TrackedWindow target, Func<TrackedWindow, WindowActionResult> action)
    {
        var key = target.Instance;
        var token = backgroundWork.Token;
        if (stopping || !actionsInFlight.TryAdd(key, 0)) return;
        _ = Task.Run(() =>
        {
            try
            {
                var current = windowTracker.Snapshot.FirstOrDefault(w => w.Instance == key && w.Application == target.Application);
                return current == null || token.IsCancellationRequested
                    ? new WindowActionResult(WindowActionStatus.WindowUnavailable) : action(current);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or
                DllNotFoundException or EntryPointNotFoundException or System.Runtime.InteropServices.ExternalException)
            { return new WindowActionResult(WindowActionStatus.Failed); }
        }, token).ContinueWith(task =>
        {
            actionsInFlight.TryRemove(key, out _);
            if (task.Status != TaskStatus.RanToCompletion || stopping || !IsHandleCreated) return;
            try
            {
                BeginInvoke(() =>
                {
                    if (stopping || IsDisposed || Disposing) return;
                    if (task.Result.Status is WindowActionStatus.WindowUnavailable or WindowActionStatus.WindowChanged or WindowActionStatus.NotEligible)
                        windowTracker.Reconcile();
                    if ((task.Result.Status is WindowActionStatus.ForegroundDenied or WindowActionStatus.Failed) &&
                        groupEntries.TryGetValue(groupKey, out var current) && current.Item.Group.Windows.Any(w => w.Instance == key))
                    {
                        string message = task.Result.Status == WindowActionStatus.ForegroundDenied
                            ? "Windows no permitió cambiar el foco." : "No se pudo realizar la acción sobre esta ventana.";
                        toolTips.Show(message, current.Button, 2400);
                    }
                });
            }
            catch (InvalidOperationException) { }
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    internal static string Ellipsize(string value, int width, Font font)
    {
        int Measure(string text) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix).Width;
        if (Measure(value) <= width) return value;
        const string ellipsis = "…";
        int low = 0, high = value.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (Measure(value[..mid] + ellipsis) <= width) low = mid;
            else high = mid - 1;
        }
        return value[..low] + ellipsis;
    }

    private void UpdateTabOrder()
    {
        searchZone.TabIndex = 0;
        row.TabIndex = 1;
        systemZone.TabIndex = 2;
        SetChildren(searchZone);
        SetChildren(row);
        SetChildren(systemZone);

        static void SetChildren(Control zone)
        {
            for (int index = 0; index < zone.Controls.Count; index++) zone.Controls[index].TabIndex = index;
        }
    }

    private void StopWindowTracking()
    {
        lock (iconGate)
        {
            if (stopping) return;
            stopping = true;
            foreach (var icon in pendingWindowIcons.Keys)
                if (pendingWindowIcons.TryRemove(icon, out _)) icon.Dispose();
        }
        windowTracker.Changed -= OnTrackedWindowsChanged;
        windowTracker.TrackingError -= OnTrackingError;
        backgroundWork.Cancel();
        windowTracker.Dispose();
        ApplicationGroups.Dispose();
    }

    private void OnDockFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (appBarRegistered && !TryRemoveAppBar())
        {
            e.Cancel = true;
            MessageBox.Show(this,
                "Windows no confirmó ABM_REMOVE. Taskbar Studio permanecerá abierto para que puedas cambiar a modo flotante e intentarlo otra vez.",
                "No se pudo retirar AppBar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        StopWindowTracking();
    }

    private void PositionDock()
    {
        if (appBarRegistered) return;
        Rectangle area = Screen.FromControl(this).WorkingArea;
        Location = manuallyPositioned ? DockPlacement.Constrain(area, Size, Location) :
            DockPlacement.BottomCenter(area, Size, LogicalToDeviceUnits(theme.Layout.BottomMargin));
    }

    private void MoveBar(Point requested, Rectangle area)
    {
        if (appBarRegistered) return;
        manuallyPositioned = true;
        if (area.Size != Screen.FromControl(this).WorkingArea.Size) FitToArea(area);
        Location = DockPlacement.Constrain(area, Size, requested);
    }

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        if (message.Msg == 0x0218) ReceivePowerBroadcast((int)message.WParam, message.LParam);
        if (message.Msg == 0x0218 && (long)message.WParam is 6 or 7 or 18) dockAudioSession?.Resume();
        if (message.Msg == 0x007E) CloseNetworkAndAudio();
        // NotifyIcon handles its own registration. Only renew the visible AppBar lease here.
        if (TaskbarCreated != 0 && message.Msg == TaskbarCreated && appBarRegistered && !stopping && !appBarTransition)
        {
            var monitor = Screen.FromHandle(Handle).Bounds;
            SetAppBarMode(false);
            if (!appBarRegistered) SetAppBarMode(true, monitor);
        }
        if (clock?.Running == true && !stopping)
        {
            // WM_TIMECHANGE, WM_SETTINGCHANGE, WM_POWERBROADCAST (resume).
            if (message.Msg is 0x001E or 0x001A || (message.Msg == 0x0218 && (long)message.WParam is 6 or 7 or 18))
            {
                if (message.Msg == 0x001A) calendar?.Close();
                clock.Synchronize();
            }
        }
        if (message.Msg == AppBarCallbackMessage && appBarRegistered)
        {
            switch ((int)message.WParam)
            {
                case 0: // ABN_STATECHANGE
                case 1: // ABN_POSCHANGED
                    QueueAppBarReposition();
                    break;
                case 2: // ABN_FULLSCREENAPP; leave z-order decisions to Windows.
                    appBarStatusItem.Text = message.LParam != 0
                        ? "AppBar registrada; una aplicación a pantalla completa puede cubrirla."
                        : "AppBar registrada.";
                    break;
            }
        }
        if (message.Msg == 0x0047 && appBarRegistered && !appBarPositioning && !updatingCapsuleRegion)
            appBar?.NotifyWindowPositionChanged(); // WM_WINDOWPOSCHANGED
        if (message.Msg is 0x0015 or 0x001A && IsHandleCreated && Visible &&
            styleSheet.HighContrast != SystemInformation.HighContrast) ApplyTheme();
        if (message.Msg is 0x007E or 0x001A or 0x02E0) // display, settings or DPI change.
        {
            if (message.Msg == 0x007E) calendar?.Close();
            if (appBarRegistered) QueueAppBarReposition();
            else QueuePosition();
        }
    }

    private void QueueAppBarReposition()
    {
        if (appBarRepositionPending || !appBarRegistered || appBar is null || !IsHandleCreated || Disposing) return;
        appBarRepositionPending = true;
        try
        {
            BeginInvoke(() =>
            {
                appBarRepositionPending = false;
                if (IsDisposed || Disposing || !appBarRegistered || appBar is null) return;
                var previous = appBar.ActualBounds;
                appBar.SetThickness(LogicalToDeviceUnits(72));
                appBarPositioning = true;
                bool positioned;
                try { positioned = appBar.Reposition(Screen.FromHandle(Handle).Bounds); }
                finally { appBarPositioning = false; }
                if (!positioned)
                {
                    if (TryRemoveAppBar())
                    {
                        manuallyPositioned = floatingReturnWasManual;
                        Location = floatingReturnLocation;
                        ApplyAppBarMenuState();
                        ApplyTheme();
                        appBarStatusItem.Text = "Windows rechazó la nueva geometría; se recuperó el modo flotante.";
                    }
                    else
                    {
                        ApplyAppBarMenuState();
                        appBarStatusItem.Text = "Windows rechazó la nueva geometría y no confirmó ABM_REMOVE; reintenta Modo flotante.";
                    }
                    return;
                }
                if (previous != appBar.ActualBounds)
                {
                    ApplyNegotiatedAppBarBounds();
                    if (previous.Width != appBar.ActualBounds.Width) ApplyTheme();
                    else FitToArea(Screen.FromHandle(Handle).WorkingArea);
                    PositionDock();
                }
                appBarStatusItem.Text = $"AppBar registrada: {appBar.ActualBounds.Width}×{appBar.ActualBounds.Height}px";
            });
        }
        catch (InvalidOperationException) { appBarRepositionPending = false; }
    }

    private void QueuePosition()
    {
        if (repositionPending || !IsHandleCreated || Disposing) return;
        repositionPending = true;
        BeginInvoke(() =>
        {
            repositionPending = false;
            if (IsDisposed || Disposing) return;
            if (appBarRegistered) { QueueAppBarReposition(); return; }
            FitToArea(Screen.FromControl(this).WorkingArea);
            PositionDock();
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (appBarRegistered && !TryRemoveAppBar())
                throw new InvalidOperationException("Windows no confirmó la retirada de AppBar. Reintente antes de destruir la ventana.");
            StopWindowTracking();
            DisposePower();
            DisposeCapsuleRegion();
            TrayIcon?.Dispose();
            TrayIcon = null;
            clock.Dispose();
            connectionsPanel?.Dispose();
            if (dockConnections != null)
            {
                dockConnections.Changed -= QueueLink;
                dockConnections.Dispose();
                dockConnections = null;
            }
            audioPanel?.Dispose();
            if (dockAudioSession != null)
            {
                dockAudioSession.Changed -= QueueAudioPresentation;
                dockAudioSession.Dispose();
                dockAudioSession = null;
            }
            calendar?.Dispose();
            searchForm?.Dispose();
            systemButton.ContextMenuStrip = null;
            systemMenu.Dispose();
            backgroundWork.Dispose();
            settingsMenu.Dispose();
            foreach (var key in groupEntries.Keys.ToArray()) RemoveGroup(key);
            toolTips.Dispose();
        }
        base.Dispose(disposing);
    }
}
