using System.Runtime.InteropServices;

namespace FloatingDock;

internal sealed class CalendarPopup : Form
{
    private readonly MonthCalendar month = new() { MaxSelectionCount = 1, ShowToday = false, ShowTodayCircle = true,
        AccessibleName = "Calendario mensual", AccessibleDescription = "Usa las flechas para seleccionar un día y RePág o AvPág para cambiar de mes." };
    private readonly Button today = new() { Text = "&Hoy", AutoSize = true, AccessibleName = "Volver a hoy" };

    internal CalendarPopup(DateTime date, Color background, Color surface, Color ink)
    {
        Text = AccessibleName = "Calendario";
        AccessibleDescription = "Selecciona una fecha. Escape cierra el calendario.";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var layout = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, FlowDirection = FlowDirection.TopDown, Padding = new Padding(4) };
        Controls.Add(layout);
        layout.Controls.AddRange([month, today]);
        BackColor = background;
        ForeColor = ink;
        today.BackColor = surface;
        today.ForeColor = ink;
        today.Click += (_, _) => { month.SetDate(month.TodayDate); month.Focus(); };
        month.TodayDate = date;
        month.SetDate(date);
        Load += (_, _) =>
        {
            // Native visual styles override MCM_SETCOLOR. Scope this choice to the month grid.
            if (!SystemInformation.HighContrast) SetWindowTheme(month.Handle, "", "");
            month.BackColor = surface;
            month.ForeColor = ink;
            month.TitleBackColor = background;
            month.TitleForeColor = ink;
            month.TrailingForeColor = SystemInformation.HighContrast ? SystemColors.GrayText : BarAppearance.Mix(surface, ink, 72);
        };
        Shown += (_, _) => month.Focus();
    }

    internal void UpdateToday(DateTime day)
    {
        if (month.TodayDate != day) month.TodayDate = day;
    }

    internal void Place(Control anchor, bool vertical)
    {
        var rect = anchor.RectangleToScreen(anchor.ClientRectangle);
        var area = Screen.FromRectangle(rect).WorkingArea;
        if (Width > area.Width || Height > area.Height)
        {
            AutoSize = false;
            AutoScroll = true;
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        }
        var preferred = vertical ? new Point(rect.Right, rect.Top) :
            new Point(rect.Right - Width, rect.Top - Height >= area.Top ? rect.Top - Height : rect.Bottom);
        Location = DockPlacement.Constrain(area, Size, preferred);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        return true;
    }

    [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(nint hwnd, string subApp, string subId);
}
