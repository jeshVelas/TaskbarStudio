namespace FloatingDock;

internal sealed partial class DockForm
{
    private const string SystemDescription = "Abrir Configuración de Windows, Sonido, Red e Internet o Bluetooth.";
    private readonly WindowsSettings windowsSettings;
    private readonly BarButton systemButton = new() { Name = "system-settings", Text = "⚙",
        AccessibleName = "Configuración de Windows", AccessibleRole = AccessibleRole.PushButton };
    private readonly ContextMenuStrip systemMenu = new() { AccessibleName = "Páginas de Configuración de Windows",
        ShowImageMargin = false, Renderer = new SettingsMenuRenderer() };

    private sealed class SettingsMenuRenderer : ToolStripSystemRenderer
    {
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var brush = new SolidBrush(e.Item.Selected ? SystemColors.Highlight : e.Item.BackColor);
            e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? SystemColors.HighlightText : e.Item.ForeColor;
            base.OnRenderItemText(e);
        }
    }

    private void AddSystemSettings()
    {
        systemButton.SetActionDescription("Mostrar páginas", SystemDescription);
        toolTips.SetToolTip(systemButton, SystemDescription);
        AddPage("Configuración general", WindowsSettings.General);
        AddPage("Sonido", WindowsSettings.Sound);
        AddPage("Red e Internet", WindowsSettings.Network);
        AddPage("Bluetooth", WindowsSettings.Bluetooth);
        systemButton.ContextMenuStrip = systemMenu;
        systemMenu.Opened += (_, _) => systemMenu.Items[0].Select();
        systemMenu.Closed += (_, e) =>
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.Keyboard && !stopping) systemButton.Focus();
        };
        systemButton.Click += (_, _) =>
        {
            if (systemMenu.Visible) { systemMenu.Close(); return; }
            var anchor = systemButton.RectangleToScreen(systemButton.ClientRectangle);
            var area = Screen.FromRectangle(anchor).WorkingArea;
            systemMenu.MaximumSize = area.Size;
            var size = systemMenu.GetPreferredSize(Size.Empty);
            var point = appBarRegistered ? new Point(anchor.Right, anchor.Top) : new Point(anchor.Left, anchor.Top - size.Height);
            if (!appBarRegistered && point.Y < area.Top) point.Y = anchor.Bottom;
            point = DockPlacement.Constrain(area, size, point);
            systemMenu.Show(systemButton, systemButton.PointToClient(point));
        };
        systemZone.Controls.Add(systemButton);

        void AddPage(string label, string target)
        {
            var item = new ToolStripMenuItem(label) { AccessibleName = label, AccessibleDescription = $"Abrir {label} en Configuración de Windows." };
            item.Click += async (_, _) => await OpenSystemPage(target);
            systemMenu.Items.Add(item);
        }
    }

    private async Task OpenSystemPage(string target)
    {
        if (stopping) return;
        var token = backgroundWork.Token;
        try
        {
            var result = await windowsSettings.OpenAsync(target, token).ConfigureAwait(false);
            if (token.IsCancellationRequested || result == SettingsOpenResult.Busy) return;
            await InvokeAsync(() =>
            {
                if (stopping) return;
                string? error = result switch
                {
                    SettingsOpenResult.Submitted => null,
                    SettingsOpenResult.Unavailable => "Windows no encontró la aplicación Configuración. Prueba Windows + I.",
                    SettingsOpenResult.Denied => "Windows denegó el acceso a Configuración. Revisa las directivas con tu administrador.",
                    _ => "Windows no pudo abrir esta página. Prueba Configuración general o Windows + I."
                };
                systemButton.SetActionDescription("Mostrar páginas", error ?? SystemDescription);
                toolTips.SetToolTip(systemButton, error ?? SystemDescription);
                if (error != null) toolTips.Show(error, systemButton, 4500);
            }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (InvalidOperationException) when (token.IsCancellationRequested) { }
    }
}
