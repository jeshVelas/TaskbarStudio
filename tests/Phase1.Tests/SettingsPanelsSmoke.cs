using System.Runtime.InteropServices;
using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowW(string className, string windowName);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")]
    private static extern nint GetDlgItem(nint dialog, int item);

    internal static void SettingsPanels(string dir, string? captures)
    {
        VisualCatalog.Loading.GetAwaiter().GetResult();
        int combinations = 0;
        foreach (var theme in new ThemeCatalog(dir).Available())
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        {
            var caseDir = Path.Combine(dir, theme.Id, dpi.ToString());
            Directory.CreateDirectory(caseDir);
            var store = new ProfileStore(caseDir);
            var draft = store.BeginEdit();
            draft.Configure(theme.Id, false, DockShortcuts.All);
            using var settings = new ThemeSettings(new ThemeCatalog(caseDir).Available(), draft, store.Icons,
                () => throw new Exception("Rendering must not save settings"));
            settings.AutoScaleMode = AutoScaleMode.None;
            settings.Scale(new SizeF(dpi / 96f, dpi / 96f));
            using var font = new Font(StudioStyle.BodyFont.FontFamily, StudioStyle.BodyFont.Size * dpi / 96f);
            settings.Font = font;
            settings.Show();
            Application.DoEvents();
            var body = (FlowLayoutPanel)Descendants(settings).Single(c => c.Name == "settings-content");
            var choices = Descendants(settings).OfType<ComboBox>().Single(c => c.AccessibleName == "Tema activo");
            var preview = Descendants(settings).OfType<PictureBox>().Single();
            foreach (string id in new[] { "minimal-light", "minimal-dark", theme.Id })
            {
                choices.SelectedItem = choices.Items.Cast<Theme>().Single(t => t.Id == id);
                var style = StudioStyle.From((Theme)choices.SelectedItem!);
                Check(settings.BackColor == style.Background && preview.BackColor == style.Surface && preview.Image != null,
                    "Theme preview must style the dialog and icon without saving");
                Check(settings.Font.Equals(font) && choices.BackColor == style.Surface && choices.ForeColor == style.Text,
                    $"Theme previews must preserve the scaled font and native input: {theme.Id}/{dpi}, " +
                    $"font={settings.Font}, expected={font}, input={choices.BackColor}/{choices.ForeColor}");
            }
            Check(!draft.Selected.ShowLabels && !Descendants(settings).OfType<Button>().Single(b => b.Text == "&Eliminar…").Enabled,
                "Preview must preserve legacy label visibility and protect the default profile");
            Check(body.AutoScroll && Descendants(settings).OfType<PanelDivider>().Count() == 2 &&
                Descendants(settings).OfType<FlowLayoutPanel>().Any(c => c.Name == "panel-heading"),
                "Settings must use shared headings, separators and scroll");
            var info = Descendants(settings).OfType<Label>().Single(l => l.Text.Contains("descripciones emergentes"));
            Check(info.MaximumSize.Width > 0 && info.Height >= info.GetPreferredSize(new Size(info.Width, 0)).Height,
                "Long settings information must remain wrapped and readable");
            var rows = body.Controls.Cast<Control>().Where(c => c.Visible).ToArray();
            for (int i = 1; i < rows.Length; i++)
                Check(!rows[i - 1].Bounds.IntersectsWith(rows[i].Bounds),
                    $"Settings rows overlap at {dpi} DPI: {rows[i - 1].Bounds}, {rows[i].Bounds}");
            var cancel = (Button)settings.CancelButton!;
            body.ScrollControlIntoView(cancel.Parent!);
            var visible = body.RectangleToClient(cancel.RectangleToScreen(cancel.ClientRectangle));
            Check(body.ClientRectangle.Contains(visible), $"Last settings action must remain reachable at {dpi} DPI: {visible}, {body.ClientRectangle}");
            cancel.Focus();
            CheckNativePanelFocus(cancel);
            body.AutoScrollPosition = Point.Empty;
            Save(settings, $"settings-{theme.Id}-{dpi}");
            settings.Close();
            Check(!Directory.EnumerateFileSystemEntries(caseDir).Any(), "Preview or cancellation wrote a profile or preference");

            var date = new DateTime(2026, 12, 5);
            var selectedStyle = StudioStyle.From(theme);
            using var calendar = new CalendarPopup(date, selectedStyle.Background, selectedStyle.Surface, selectedStyle.Text);
            calendar.AutoScaleMode = AutoScaleMode.None;
            calendar.Scale(new SizeF(dpi / 96f, dpi / 96f));
            calendar.Font = font;
            calendar.Show();
            Application.DoEvents();
            var month = Descendants(calendar).OfType<MonthCalendar>().Single();
            var today = Descendants(calendar).OfType<Button>().Single();
            Check(month.Width >= month.SingleMonthSize.Width && month.Height >= month.SingleMonthSize.Height,
                $"Native calendar grid clipped at {dpi} DPI: {month.Size}, required={month.SingleMonthSize}");
            Check(ContrastRatio(month.TitleBackColor, month.BackColor) >= 4.5 &&
                ContrastRatio(month.TitleForeColor, month.TitleBackColor) >= 4.5,
                "Native weekday and month title colors must both retain readable contrast");
            Check(month.TodayDate == date && month.SelectionStart == date && month.MaxSelectionCount == 1 &&
                month.AccessibilityObject.Name == "Calendario mensual" && calendar.BackColor == selectedStyle.Background,
                "Calendar must retain its injected date, native selection and accessible identity");
            month.Focus();
            Key(month, Keys.PageDown, dispatch: true);
            Check(month.SelectionStart.Month == date.AddMonths(1).Month, "Native next-month navigation changed");
            Key(month, Keys.PageUp, dispatch: true);
            Key(month, Keys.Right, dispatch: true);
            Check(month.SelectionStart == date.AddDays(1), "Native day navigation changed");
            calendar.UpdateToday(date.AddDays(2));
            Check(month.TodayDate == date.AddDays(2) && month.SelectionStart == date.AddDays(1),
                "Updating today must not change the user's selection");
            Check(Key(month, Keys.Tab) && today.Focused && Key(today, Keys.Shift | Keys.Tab) && month.Focused,
                "Calendar header and separator must not enter the tab sequence");
            today.PerformClick();
            Check(month.Focused && month.SelectionStart == date.AddDays(2), "Today must restore date and calendar focus");
            today.Focus();
            CheckNativePanelFocus(today);
            Save(calendar, $"calendar-{theme.Id}-{dpi}");
            Check(Key(today, Keys.Escape) && calendar.IsDisposed, "Escape must close the calendar");
            combinations++;
        }
        Check(combinations == 8, "Both themes and four simulated DPI values are required");

        void Save(Form form, string name)
        {
            if (captures == null) return;
            Directory.CreateDirectory(captures);
            using var bitmap = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            bitmap.Save(Path.Combine(captures, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    internal static void ProfileDeletion(string dir)
    {
        var store = new ProfileStore(dir);
        var draft = store.BeginEdit();
        draft.Create("Perfil temporal para eliminar");
        store.Apply(draft);
        var catalog = Path.Combine(dir, "TaskbarStudio", "Profiles", "profiles.json");
        var original = File.ReadAllBytes(catalog);
        using var dialog = new ThemeSettings(new ThemeCatalog(dir).Available(), draft, store.Icons, () => store.Apply(draft));
        dialog.Show();
        var remove = Descendants(dialog).OfType<Button>().Single(b => b.Text == "&Eliminar…");
        void Answer(int item)
        {
            using var timer = new System.Windows.Forms.Timer { Interval = 40 };
            bool answered = false;
            timer.Tick += (_, _) =>
            {
                nint message = FindWindowW("#32770", "Eliminar perfil");
                if (message == 0) return;
                GetWindowThreadProcessId(message, out uint owner);
                if (owner != Environment.ProcessId) return;
                timer.Stop();
                answered = true;
                SendMessageW(GetDlgItem(message, item), 0x00F5, 0, 0); // BM_CLICK, own test dialog only
            };
            timer.Start();
            remove.PerformClick();
            Check(answered, "Native deletion confirmation was not displayed");
        }
        Answer(7); // No
        Check(draft.Profiles.Count == 2 && File.ReadAllBytes(catalog).SequenceEqual(original), "No must preserve the profile");
        Answer(6); // Yes: change only the temporary draft until Apply
        Check(draft.Profiles.Count == 1 && draft.Selected.Id == Profile.DefaultId && !remove.Enabled &&
            File.ReadAllBytes(catalog).SequenceEqual(original), "Deletion must protect default and remain uncommitted until Apply");
        dialog.Close();
        Check(new ProfileStore(dir).LoadActive().Name == "Perfil temporal para eliminar", "Cancel after deletion changed the persisted profile");
    }
}
