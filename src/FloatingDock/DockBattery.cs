using System.Drawing.Drawing2D;

namespace FloatingDock;

internal sealed partial class DockForm
{
    private readonly BarButton batteryButton = new() { Name = "battery", AccessibleName = "Batería y energía",
        AccessibleRole = AccessibleRole.PushButton, Visible = false, TabStop = false };
    private readonly PowerMonitor powerMonitor;
    private BatteryPanel? batteryPanel;
    private bool batteryVisible, powerReadPosted;
    private int powerHandleGeneration;
    internal BatteryState DisplayedBattery => powerMonitor.State;

    private void AddBattery()
    {
        batteryButton.Paint += DrawBattery;
        batteryButton.Click += (_, _) =>
        {
            if (batteryPanel != null) { batteryPanel.Close(); return; }
            powerMonitor.Refresh();
            if (!powerMonitor.ShowIndicator) return;
            CloseNetworkAndAudio();
            calendar?.Close();
            settingsMenu.Close();
            systemMenu.Close();
            foreach (var entry in groupEntries.Values) entry.Menu.Close();
            batteryPanel = new BatteryPanel(batteryButton, appBarRegistered, powerMonitor, new(styleSheet));
            batteryPanel.FormClosed += (_, _) => batteryPanel = null;
            batteryPanel.Show(this);
        };
        powerMonitor.Changed += RenderBattery;
        clock.Synchronized += ReconcilePower;
        Shown += (_, _) => powerMonitor.Start(Handle);
        LocationChanged += (_, _) => batteryPanel?.Place();
        batteryButton.LocationChanged += (_, _) => batteryPanel?.Place();
        systemZone.Controls.Add(batteryButton);
    }

    private void ReconcilePower() { if (!stopping && !Disposing) powerMonitor.Reconcile(); }

    private void RenderBattery()
    {
        if (stopping || Disposing || IsDisposed) return;
        bool show = powerMonitor.ShowIndicator;
        bool changed = batteryVisible != show;
        bool restoreFocus = !show && (batteryButton.Focused || batteryPanel?.ContainsFocus == true);
        batteryVisible = show;
        batteryButton.Visible = batteryButton.TabStop = show;
        batteryButton.SetActionDescription("Abrir información de batería", powerMonitor.State.Description);
        toolTips.SetToolTip(batteryButton, powerMonitor.State.Description);
        if (!show) batteryPanel?.Close();
        if (changed)
        {
            FitToArea(Screen.FromControl(this).WorkingArea);
            PositionDock();
            UpdateTabOrder();
        }
        batteryButton.Invalidate();
        if (restoreFocus && audioButton.CanFocus) audioButton.Focus();
    }

    private void ReceivePowerBroadcast(int code, nint data)
    {
        if (stopping || Disposing || !powerMonitor.Signal(code, data) || powerReadPosted || !IsHandleCreated) return;
        int generation = powerHandleGeneration;
        powerReadPosted = true;
        try
        {
            BeginInvoke(() =>
            {
                if (generation != powerHandleGeneration) return;
                powerReadPosted = false;
                if (!stopping && !Disposing && !IsDisposed) powerMonitor.Refresh();
            });
        }
        catch (InvalidOperationException) { powerReadPosted = false; }
    }

    private void DetachPower()
    {
        powerHandleGeneration++;
        powerReadPosted = false;
        powerMonitor?.Detach();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        DetachPower();
        base.OnHandleDestroyed(e);
    }

    private void DisposePower()
    {
        DetachPower();
        clock.Synchronized -= ReconcilePower;
        powerMonitor.Changed -= RenderBattery;
        batteryPanel?.Dispose();
        batteryPanel = null;
        powerMonitor.Dispose();
    }

    // Original native vector, shared by both catalog variants. No bitmap or font ownership.
    private void DrawBattery(object? sender, PaintEventArgs e)
    {
        int inset = batteryButton.LogicalToDeviceUnits(4);
        var bounds = Rectangle.Inflate(batteryButton.ClientRectangle, -inset, -inset);
        int labelHeight = batteryButton.Font.Height;
        int glyphHeight = Math.Min(batteryButton.LogicalToDeviceUnits(14), bounds.Height - labelHeight - 1);
        if (glyphHeight <= 2 || bounds.Width <= 4) return;
        int glyphWidth = Math.Min(bounds.Width, batteryButton.LogicalToDeviceUnits(26));
        var glyph = new Rectangle(bounds.Left + (bounds.Width - glyphWidth) / 2, bounds.Top, glyphWidth, glyphHeight);
        BatteryGlyph.Draw(e.Graphics, glyph, powerMonitor.State, styleSheet.Artwork);
        var label = new Rectangle(bounds.Left, bounds.Bottom - labelHeight, bounds.Width, labelHeight);
        string text = powerMonitor.State.Percent is int percent ? $"{percent}%" : "?";
        TextRenderer.DrawText(e.Graphics, text, batteryButton.Font, label, styleSheet.Text,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal static class BatteryGlyph
{
    internal static void Draw(Graphics graphics, Rectangle bounds, BatteryState state, Color ink)
    {
        if (bounds.Width < 4 || bounds.Height < 4) return;
        var saved = graphics.Save();
        try
        {
            graphics.TranslateTransform(bounds.Left, bounds.Top);
            graphics.ScaleTransform(bounds.Width / 26f, bounds.Height / 14f);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ink, 1.2f);
            using var fill = new SolidBrush(ink);
            graphics.DrawRectangle(pen, 1, 2, 17, 10);
            graphics.FillRectangle(fill, 18, 5, 2, 4);
            if (state.Percent is int percent && percent > 0)
                graphics.FillRectangle(fill, 3, 4, 13 * percent / 100f, 6);
            if (state.Flow == BatteryFlow.Charging)
                graphics.DrawLines(pen, [new(24, 1), new(21, 7), new(25, 7), new(22, 13)]);
            else if (state.Flow == BatteryFlow.Discharging)
            {
                graphics.DrawLine(pen, 23, 2, 23, 12);
                graphics.DrawLines(pen, [new(21, 9), new(23, 12), new(25, 9)]);
            }
            else if (state.Flow == BatteryFlow.Connected)
            {
                graphics.DrawLine(pen, 21, 4, 25, 4);
                graphics.DrawLine(pen, 22, 1, 22, 7);
                graphics.DrawLine(pen, 24, 1, 24, 7);
            }
        }
        finally { graphics.Restore(saved); }
    }
}
