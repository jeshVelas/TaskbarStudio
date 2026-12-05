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
        AutoScaleDimensions = new SizeF(96, 96);
        PanelPresentation.Initialize(this);
        var presentation = PanelPresentation.FromColors(background, surface, ink);
        presentation.ApplySurface(this);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var layout = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, FlowDirection = FlowDirection.TopDown, Padding = new Padding(PanelPresentation.ContentInset) };
        Controls.Add(layout);
        var separator = presentation.Separator();
        separator.Width = month.Width;
        month.SizeChanged += (_, _) => separator.Width = month.Width;
        month.Margin = new Padding(0, 0, 0, PanelPresentation.RowGap);
        layout.Controls.AddRange([presentation.Heading("Calendario", DockArtwork.Calendar), separator,
            month, presentation.Actions(today)]);
        today.Click += (_, _) => { month.SetDate(month.TodayDate); month.Focus(); };
        month.TodayDate = date;
        month.SetDate(date);
        void RefreshCalendar()
        {
            if (IsDisposed || Disposing || !month.IsHandleCreated) return;
            month.BackColor = presentation.Style.Surface;
            month.ForeColor = presentation.Style.Text;
            // MonthCalendar also uses TitleBackColor as the weekday text ink.
            // A contrasting native title band keeps both title and weekdays legible.
            month.TitleBackColor = presentation.Style.Text;
            month.TitleForeColor = presentation.Style.Surface;
            month.TrailingForeColor = SystemInformation.HighContrast ? SystemColors.GrayText : BarAppearance.Mix(surface, ink, 72);
            // Disabling visual styles may reset native colors while the managed
            // properties still have their previous values. Reapply to this HWND.
            var colors = new[] { presentation.Style.Background, presentation.Style.Text,
                month.TitleBackColor, month.TitleForeColor, presentation.Style.Surface, month.TrailingForeColor };
            for (int i = 0; i < colors.Length; i++)
                SendMessageW(month.Handle, 0x100A, i, ColorTranslator.ToWin32(colors[i])); // MCM_SETCOLOR
            month.Size = month.SingleMonthSize;
        }
        Load += (_, _) =>
        {
            // Native visual styles override MCM_SETCOLOR. Scope this choice to the month grid.
            if (!SystemInformation.HighContrast) SetWindowTheme(month.Handle, "", "");
            RefreshCalendar();
        };
        DpiChanged += (_, _) => BeginInvoke(RefreshCalendar);
        month.FontChanged += (_, _) =>
        {
            if (IsHandleCreated && !IsDisposed && !Disposing) BeginInvoke(RefreshCalendar);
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

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);
}
