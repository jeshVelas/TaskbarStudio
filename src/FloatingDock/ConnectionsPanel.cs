namespace FloatingDock;

internal sealed class ConnectionsPanel : Form
{
    private readonly Control anchor;
    private readonly bool vertical;
    private readonly Label ethernet = Line("Ethernet");
    private readonly ComboBox adapters = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Adaptador Wi-Fi" };
    private readonly Label link = Line("Estado Wi-Fi");
    private readonly ListBox networks = new() { AccessibleName = "Redes disponibles", IntegralHeight = false, FormattingEnabled = true };
    private readonly Label feedback = Line("Estado de la operación");
    private readonly Button connect = new() { Text = "Conectar", Enabled = false };
    private readonly Button refresh = new() { Text = "Actualizar", Enabled = false };
    private readonly Button privacy = new() { Text = "Privacidad de ubicación", Visible = false };
    private readonly Button advanced = new() { Text = "Red e Internet" };
    private WifiAdapter? selected;
    private Guid? chosenAdapter;
    private HashSet<string> ambiguousNames = [];
    private ConnectionView? rendered;
    private bool rendering;
    private bool updatingList;
    private int panelVersion;
    private (Guid? Id, string? Ssid, string? Profile, WifiLink? Link, WifiTarget? Pending) paintedAssociation;
    private int posted;
    internal ConnectionSession? Session { get; private set; }

    internal ConnectionsPanel(Control anchor, bool vertical, ConnectionSession session, Action<string> settings)
    {
        this.anchor = anchor;
        this.vertical = vertical;
        Text = AccessibleName = "Conexiones";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        BackColor = anchor.FindForm()!.BackColor;
        ForeColor = anchor.ForeColor;
        ClientSize = new Size(415, 362);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 7, AutoScroll = true };
        layout.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (int i = 0; i < layout.RowCount; i++) layout.RowStyles.Add(i == 3 ? new(SizeType.Percent, 100) : new(SizeType.AutoSize));
        Controls.Add(layout);
        Add(ethernet, 0);
        Add(adapters, 1);
        Add(link, 2);
        Add(networks, 3);
        Add(feedback, 4);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, TabIndex = 4 };
        var pages = new FlowLayoutPanel { AutoSize = true, WrapContents = true, TabIndex = 5 };
        actions.Controls.AddRange([connect, refresh]);
        pages.Controls.AddRange([privacy, advanced]);
        Add(actions, 5);
        Add(pages, 6);
        foreach (var control in new Control[] { adapters, networks, connect, refresh, privacy, advanced })
        {
            control.BackColor = anchor.BackColor;
            control.ForeColor = anchor.ForeColor;
            if (control is Button button)
            {
                button.AutoSize = true;
                button.UseVisualStyleBackColor = false;
                KeyboardIndicator.Apply(button);
            }
        }
        adapters.DrawMode = networks.DrawMode = DrawMode.OwnerDrawFixed;
        void SizeRows() => adapters.ItemHeight = networks.ItemHeight = Font.Height + LogicalToDeviceUnits(10);
        SizeRows();
        DpiChanged += (_, _) => SizeRows();
        adapters.DrawItem += (_, e) =>
        {
            if (e.Index >= 0) KeyboardIndicator.Row(e, adapters.Items[e.Index]!.ToString()!, adapters,
                adapters.Focused && (e.State & (DrawItemState.Selected | DrawItemState.Focus)) != 0);
        };
        networks.DrawItem += (_, e) =>
        {
            if (e.Index >= 0) KeyboardIndicator.Row(e, networks.GetItemText(networks.Items[e.Index])!, networks,
                (e.State & DrawItemState.Selected) != 0);
        };
        // Native list controls can receive focus with no selected row (also when empty).
        layout.Paint += (_, e) =>
        {
            foreach (Control c in new Control[] { adapters, networks })
                if (c.ContainsFocus) KeyboardIndicator.DrawForSurface(e.Graphics,
                    Rectangle.Inflate(c.Bounds, LogicalToDeviceUnits(4), LogicalToDeviceUnits(4)), BackColor, DeviceDpi);
        };
        foreach (Control c in new Control[] { adapters, networks })
        {
            c.GotFocus += (_, _) => layout.Invalidate();
            c.LostFocus += (_, _) => layout.Invalidate();
        }
        adapters.SelectedIndexChanged += (_, _) =>
        {
            if (rendering) return;
            chosenAdapter = (adapters.SelectedItem as WifiAdapter)?.Id;
            RenderNetworks(null);
        };
        networks.SelectedIndexChanged += (_, _) => { if (!updatingList) Buttons(); };
        networks.Format += (_, e) =>
        {
            if (e.ListItem is not WifiNetwork n || selected == null) return;
            var label = n.ToString();
            if (ambiguousNames.Contains(n.Target.Ssid))
                label += $" · autenticación {n.Target.Auth}, cifrado {n.Target.Cipher}, BSS {n.Target.BssType}";
            if (selected.Matches(n.Target) && rendered?.Pending != n.Target) label += " · conectada";
            e.Value = label;
        };
        refresh.Click += (_, _) => { if (Session?.RefreshNetworks(selected?.Id ?? Guid.Empty) == true) LockActions(); };
        connect.Click += (_, _) =>
        {
            if (networks.SelectedItem is not WifiNetwork n || selected == null) return;
            var shown = selected;
            if (shown.Link == WifiLink.Connected && !ConfirmSwitch(WifiNetwork.DisplayName(n.Target.Ssid))) return;
            if (Session?.Connect(n, shown) == true) LockActions();
        };
        AcceptButton = connect;
        privacy.Click += (_, _) => settings(WindowsSettings.Location);
        advanced.Click += (_, _) => settings(WindowsSettings.Network);
        Shown += (_, _) =>
        {
            Place();
            Session = session;
            Session.Changed += QueueRender;
            panelVersion = Session.SetPanelOpen(true);
            Render();
        };

        void Add(Control c, int row) { c.Dock = DockStyle.Fill; c.TabIndex = row; layout.Controls.Add(c, 0, row); }
    }

    private bool ConfirmSwitch(string ssid)
    {
        using var dialog = new Form { Text = "Cambiar de red", FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = BackColor, ForeColor = ForeColor, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false };
        var body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(LogicalToDeviceUnits(10)) };
        body.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(LogicalToDeviceUnits(320), 0),
            UseMnemonic = false, Text = $"Cambiar a {ssid} interrumpirá la conexión Wi-Fi actual de este adaptador." });
        var buttons = new FlowLayoutPanel { AutoSize = true };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel };
        var accept = new Button { Text = "Cambiar de red", DialogResult = DialogResult.OK };
        foreach (var button in new[] { cancel, accept })
        {
            button.AutoSize = true;
            button.BackColor = anchor.BackColor;
            button.ForeColor = anchor.ForeColor;
            KeyboardIndicator.Apply(button);
            buttons.Controls.Add(button);
        }
        body.Controls.Add(buttons);
        dialog.Controls.Add(body);
        dialog.CancelButton = cancel;
        dialog.Shown += (_, _) => cancel.Focus();
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    private static Label Line(string name) => new() { AutoSize = true, AccessibleName = name, UseMnemonic = false,
        MaximumSize = new Size(390, 0), Padding = new Padding(0, 3, 0, 3) };

    internal void Place()
    {
        var rect = anchor.RectangleToScreen(anchor.ClientRectangle);
        var area = Screen.FromRectangle(rect).WorkingArea;
        MaximumSize = area.Size;
        var bar = anchor.FindForm()!.Bounds;
        int gap = LogicalToDeviceUnits(3);
        var at = vertical ? new Point(bar.Right + gap, rect.Top) :
            new Point(rect.Right - Width, bar.Top - Height - gap >= area.Top ? bar.Top - Height - gap : bar.Bottom + gap);
        Location = DockPlacement.Constrain(area, Size, at);
    }

    private void QueueRender()
    {
        if (Interlocked.Exchange(ref posted, 1) != 0) return;
        try { BeginInvoke(() => { Interlocked.Exchange(ref posted, 0); Render(); }); }
        catch (InvalidOperationException) { Interlocked.Exchange(ref posted, 0); }
    }

    private void Render()
    {
        if (IsDisposed || Disposing || Session == null) return;
        rendered = Session.View;
        if (rendered.PanelVersion != panelVersion) { feedback.Text = "Consultando adaptadores…"; return; }
        var keep = (networks.SelectedItem as WifiNetwork)?.Target;
        ethernet.AccessibleDescription = ethernet.Text = $"Ethernet · {rendered.Adapters.Ethernet}";
        rendering = true;
        try
        {
            var current = rendered.Wifi.Adapters;
            if (!adapters.Items.Cast<WifiAdapter>().Select(a => (a.Id, a.Name)).SequenceEqual(current.Select(a => (a.Id, a.Name))))
            {
                adapters.BeginUpdate();
                try { adapters.Items.Clear(); adapters.Items.AddRange(current); }
                finally { adapters.EndUpdate(); }
            }
            var choice = current.FirstOrDefault(a => a.Id == chosenAdapter);
            if (choice == null) chosenAdapter = null;
            choice ??= rendered.Wifi.Preferred;
            int index = Array.FindIndex(current, a => a.Id == choice?.Id);
            if (adapters.SelectedIndex != index) adapters.SelectedIndex = index;
        }
        finally { rendering = false; }
        RenderNetworks(keep);
    }

    private void RenderNetworks(WifiTarget? keep)
    {
        if (rendered == null) return;
        selected = rendered.Wifi.Adapters.FirstOrDefault(a => a.Id == (adapters.SelectedItem as WifiAdapter)?.Id);
        ambiguousNames = selected?.Networks.GroupBy(n => n.Target.Ssid).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet() ?? [];
        adapters.Enabled = adapters.Items.Count > 1 && !rendered.Busy;
        string state = selected?.Link switch
        {
            WifiLink.Connected when rendered.Pending?.Adapter == selected.Id && selected.Matches(rendered.Pending) => "verificando conexión…",
            WifiLink.Connected => selected.CurrentSsid is string ssid ?
                $"conectado a {WifiNetwork.DisplayName(ssid)} · {selected.Signal} %" : "conectado",
            WifiLink.Disconnected => "desconectado",
            WifiLink.RadioOff => "deshabilitado",
            WifiLink.Changing => "conexión en transición",
            WifiLink.Unavailable => "estado desconocido",
            _ when rendered.Loading => "consultando…",
            _ when rendered.Wifi.Error != null => "consulta no disponible",
            _ => "sin adaptador visible"
        };
        link.AccessibleDescription = link.Text = $"Wi-Fi · {state}";
        privacy.Visible = selected?.Denied == true;
        var rows = selected?.Networks ?? [];
        var association = (selected?.Id, selected?.CurrentSsid, selected?.CurrentProfile, selected?.Link, rendered.Pending);
        if (!networks.Items.Cast<WifiNetwork>().SequenceEqual(rows))
        {
            int top = networks.TopIndex;
            updatingList = true;
            networks.BeginUpdate();
            try
            {
                networks.Items.Clear();
                networks.Items.AddRange(rows);
                networks.SelectedIndex = Array.FindIndex(rows, n => n.Target == keep);
                if (rows.Length > 0) networks.TopIndex = Math.Clamp(top, 0, rows.Length - 1);
            }
            finally { networks.EndUpdate(); updatingList = false; }
        }
        else if (association != paintedAssociation) networks.Invalidate();
        paintedAssociation = association;
        var messages = new List<string?> { rendered.Status, rendered.Wifi.Error, selected?.Error };
        if (selected?.Denied == true) messages.Add("Windows restringe los detalles de Wi-Fi. Revisa el permiso de ubicación y pulsa Actualizar.");
        else if (selected is { Networks.Length: 0, Error: null, Link: WifiLink.Disconnected or WifiLink.Connected }) messages.Add("Sin redes disponibles.");
        feedback.AccessibleDescription = feedback.Text = string.Join(" ", messages.Where(s => !string.IsNullOrEmpty(s)));
        Buttons();
    }

    private void LockActions() => refresh.Enabled = connect.Enabled = false;
    private void Buttons()
    {
        refresh.Enabled = rendered is { Busy: false, Loading: false };
        connect.Text = selected?.Link == WifiLink.Connected ? "Cambiar de red…" : "Conectar";
        connect.Enabled = refresh.Enabled && selected is { Denied: false } && networks.SelectedItem is WifiNetwork { CanConnect: true } n &&
            !selected.Matches(n.Target) && (selected.Link == WifiLink.Disconnected || selected is { Link: WifiLink.Connected, CurrentSsid: not null });
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        if (anchor.CanFocus) { anchor.FindForm()?.Activate(); anchor.Focus(); }
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Session != null) { Session.Changed -= QueueRender; Session.SetPanelOpen(false); Session = null; }
        base.Dispose(disposing);
    }
}

internal sealed partial class DockForm
{
    private readonly BarButton connectionsButton = new() { Name = "connections", Text = "🌐", AccessibleName = "Conexiones",
        AccessibleRole = AccessibleRole.PushButton };
    private ConnectionsPanel? connectionsPanel;
    private readonly Func<ConnectionSession> startConnections;
    private ConnectionSession? dockConnections;
    internal WifiLink DisplayedLink { get; private set; } = WifiLink.Unavailable;
    internal string DisplayedEthernet { get; private set; } = "sin adaptador visible";
    internal bool WifiDetailsRestricted { get; private set; }
    private bool HasEthernetAdapter => !DisplayedEthernet.Equals("sin adaptador visible", StringComparison.OrdinalIgnoreCase);
    private bool EthernetConnected => DisplayedEthernet.Split(", ", StringSplitOptions.TrimEntries)
        .Contains("conectado", StringComparer.OrdinalIgnoreCase);
    private int linkPosted;

    private ConnectionSession ObserveConnections()
    {
        if (dockConnections != null) return dockConnections;
        dockConnections = startConnections();
        dockConnections.Changed += QueueLink;
        RenderLink(); // Also consume a publication that preceded subscription.
        return dockConnections;
    }

    private void QueueLink()
    {
        if (Interlocked.Exchange(ref linkPosted, 1) != 0) return;
        try { BeginInvoke(() => { Interlocked.Exchange(ref linkPosted, 0); RenderLink(); }); }
        catch (InvalidOperationException) { Interlocked.Exchange(ref linkPosted, 0); }
    }

    private void RenderLink()
    {
        if (dockConnections == null || stopping || IsDisposed) return;
        var view = dockConnections.View;
        var link = view.DockLink;
        bool restricted = view.Wifi.Adapters.Any(adapter => adapter.Denied);
        string ethernet = view.Adapters.Ethernet;
        string? wifiError = view.Wifi.Error;
        string description = link switch
        {
            WifiLink.Connected => "Wi-Fi conectado",
            WifiLink.Disconnected => "Wi-Fi desconectado",
            WifiLink.RadioOff => "Wi-Fi deshabilitado",
            WifiLink.Changing => "Wi-Fi en transición",
            _ => "Estado Wi-Fi desconocido"
        };
        if (restricted) description += " · detalles de Wi-Fi restringidos; enlace según Windows";
        if (!string.IsNullOrWhiteSpace(wifiError)) description += $" · {wifiError}";
        description += $" · Ethernet: {ethernet} · acceso a Internet no comprobado";
        bool changed = DisplayedLink != link || DisplayedEthernet != ethernet || WifiDetailsRestricted != restricted ||
            !StringComparer.Ordinal.Equals(connectionsButton.AccessibleDescription, description);
        DisplayedLink = link;
        DisplayedEthernet = ethernet;
        WifiDetailsRestricted = restricted;
        connectionsButton.SetActionDescription("Abrir conexiones", description);
        if (toolTips.GetToolTip(connectionsButton) != description) toolTips.SetToolTip(connectionsButton, description);
        if (changed) connectionsButton.Invalidate();
    }

    private void DrawLink(object? sender, PaintEventArgs e)
    {
        string mark = DisplayedLink switch
        {
            WifiLink.Connected => "✓",
            WifiLink.Disconnected => "×",
            WifiLink.RadioOff => "–",
            WifiLink.Changing => "…",
            _ => "?"
        };
        int side = Math.Min(connectionsButton.LogicalToDeviceUnits(18), Math.Min(connectionsButton.Width, connectionsButton.Height));
        int margin = connectionsButton.LogicalToDeviceUnits(2);
        var rect = new Rectangle(connectionsButton.Width - side - margin, connectionsButton.Height - side - margin, side, side);
        Color stateColor = LinkColor(DisplayedLink);
        using var background = new SolidBrush(styleSheet.HighContrast ? SystemColors.Control : styleSheet.Surface);
        using var border = new Pen(styleSheet.HighContrast ? SystemColors.ControlText : stateColor,
            Math.Max(1, connectionsButton.LogicalToDeviceUnits(1)));
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.FillEllipse(background, rect);
        e.Graphics.DrawEllipse(border, rect);
        var textBounds = Rectangle.Inflate(rect, -connectionsButton.LogicalToDeviceUnits(1), -connectionsButton.LogicalToDeviceUnits(1));
        TextRenderer.DrawText(e.Graphics, mark, connectionsButton.Font, textBounds,
            styleSheet.HighContrast ? SystemColors.ControlText : stateColor,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        if (!HasEthernetAdapter) return;
        int ethernetSide = Math.Min(connectionsButton.LogicalToDeviceUnits(14),
            Math.Min(connectionsButton.Width, connectionsButton.Height));
        var ethernetRect = new Rectangle(margin, margin, ethernetSide, ethernetSide);
        bool disabled = DisplayedEthernet.Contains("deshabilitado", StringComparison.OrdinalIgnoreCase);
        bool down = DisplayedEthernet.Split(", ", StringSplitOptions.TrimEntries)
            .Contains("desconectado", StringComparer.OrdinalIgnoreCase);
        bool dark = BackColor.GetBrightness() < .45f;
        Color ethernetColor = styleSheet.HighContrast ? SystemColors.ControlText : EthernetConnected
            ? dark ? Color.LightGreen : Color.FromArgb(0, 105, 62)
            : disabled ? styleSheet.Text
            : down ? dark ? Color.LightSalmon : Color.FromArgb(166, 47, 36)
            : dark ? Color.Khaki : Color.FromArgb(112, 80, 0);
        using var ethernetBackground = new SolidBrush(styleSheet.HighContrast ? SystemColors.Control : styleSheet.Surface);
        using var ethernetBorder = new Pen(styleSheet.HighContrast ? SystemColors.ControlText : ethernetColor,
            Math.Max(1, connectionsButton.LogicalToDeviceUnits(1)));
        e.Graphics.FillEllipse(ethernetBackground, ethernetRect);
        e.Graphics.DrawEllipse(ethernetBorder, ethernetRect);
        TextRenderer.DrawText(e.Graphics, "E", connectionsButton.Font, ethernetRect, ethernetColor,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private Color LinkColor(WifiLink link)
    {
        if (styleSheet.HighContrast) return SystemColors.ControlText;
        bool dark = BackColor.GetBrightness() < .45f;
        return link switch
        {
            WifiLink.Connected => dark ? Color.LightGreen : Color.FromArgb(0, 105, 62),
            WifiLink.Disconnected => dark ? Color.LightSalmon : Color.FromArgb(166, 47, 36),
            WifiLink.RadioOff => styleSheet.Text,
            WifiLink.Changing => dark ? Color.LightSkyBlue : Color.FromArgb(31, 91, 151),
            _ => dark ? Color.Khaki : Color.FromArgb(112, 80, 0)
        };
    }
    private void CloseNetworkAndAudio() { connectionsPanel?.Close(); audioPanel?.Close(); }

    private void AddConnections()
    {
        Shown += (_, _) => ObserveConnections();
        connectionsButton.Paint += DrawLink;
        connectionsButton.SetActionDescription("Abrir conexiones", "Consultar Wi-Fi y Ethernet o conectar con un perfil guardado.");
        toolTips.SetToolTip(connectionsButton, connectionsButton.AccessibleDescription);
        connectionsButton.Click += (_, _) =>
        {
            if (connectionsPanel != null) { connectionsPanel.Close(); return; }
            audioPanel?.Close();
            calendar?.Close();
            settingsMenu.Close();
            systemMenu.Close();
            foreach (var entry in groupEntries.Values) entry.Menu.Close();
            connectionsPanel = new ConnectionsPanel(connectionsButton, appBarRegistered, ObserveConnections(), page => _ = OpenSystemPage(page));
            connectionsPanel.FormClosed += (_, _) => connectionsPanel = null;
            connectionsPanel.Place();
            connectionsPanel.Show(this);
        };
        LocationChanged += (_, _) => connectionsPanel?.Place();
        connectionsButton.LocationChanged += (_, _) => connectionsPanel?.Place();
        systemZone.Controls.Add(connectionsButton);
    }
}
