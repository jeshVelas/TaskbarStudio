using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static class PanelPresentationSmoke
{
    internal static void Render(string dir)
    {
        int rendered = 0;
        foreach (var theme in new ThemeCatalog(dir).Available())
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        {
            var presentation = new PanelPresentation(StudioStyle.From(theme));
            using var form = new Form { ClientSize = new Size(360, 300), AutoScaleMode = AutoScaleMode.None,
                ShowInTaskbar = false };
            presentation.ApplySurface(form);
            PanelPresentation.Initialize(form);
            var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, Padding = new Padding(PanelPresentation.ContentInset), AutoScroll = true };
            var header = presentation.Header("Salida de audio");
            var info = presentation.Message("No hay un dispositivo disponible. Conecta una salida de audio para continuar.", 310);
            var error = presentation.Message("Windows no pudo completar la operación. Puedes volver a intentarlo.", 310, error: true);
            using var divider = presentation.Separator();
            divider.Width = 310;
            var action = new Button { Text = "Reintentar", AutoSize = true, TabIndex = 2, AccessibleName = "Reintentar" };
            var disabled = new Button { Text = "Silenciar", Enabled = false, AutoSize = true, TabIndex = 3 };
            var input = new TextBox { Text = "Consulta", Width = 310, TabIndex = 0 };
            presentation.ApplyButton(action);
            presentation.ApplyButton(disabled);
            presentation.ApplyInput(input);
            body.Controls.AddRange([header, input, divider, info, error, action, disabled]);
            form.Controls.Add(body);
            // This is an offscreen WinForms layout simulation, not physical monitor DPI.
            form.CreateControl();
            form.Scale(new SizeF(dpi / 96f, dpi / 96f));
            // Manual Scale changes bounds, not the inherited font with AutoScaleMode.None.
            using var simulatedFont = new Font(StudioStyle.BodyFont.FontFamily,
                StudioStyle.BodyFont.Size * dpi / 96f, StudioStyle.BodyFont.Style);
            form.Font = simulatedFont;
            form.PerformLayout();
            body.PerformLayout();
            using var bitmap = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            Check(form.BackColor == presentation.Style.Background && input.BackColor == presentation.Style.Surface,
                "Panel and input surfaces must share the selected StudioStyle");
            Check(header.ForeColor == presentation.Style.Text && info.ForeColor == presentation.Style.Text &&
                error.AccessibleRole == AccessibleRole.Alert && info.AccessibleRole == AccessibleRole.StaticText,
                "Informational and error text must retain readable ink and semantic roles");
            Check(info.GetPreferredSize(new Size(info.MaximumSize.Width, 0)).Height > info.Font.Height &&
                info.Bounds.Right <= body.ClientSize.Width && action.Bounds.Right <= body.ClientSize.Width,
                $"Wrapped message/actions clipped at {theme.Id}/{dpi}: message={info.Bounds}, " +
                $"preferred={info.GetPreferredSize(new Size(info.MaximumSize.Width, 0))}, font={info.Font.Height}, " +
                $"action={action.Bounds}, body={body.ClientSize}");
            Check(!disabled.Enabled && action.TabIndex == 2 && input.TabIndex == 0 && action.TabStop,
                "Styling must not change enabled state or keyboard order");
            Check(!divider.TabStop && divider.AccessibleRole == AccessibleRole.Separator,
                "A separator must not enter the keyboard sequence");
            using var separatorBitmap = new Bitmap(divider.Width, divider.Height);
            divider.DrawToBitmap(separatorBitmap, divider.ClientRectangle);
            Check(separatorBitmap.GetPixel(divider.Width / 2, 0).ToArgb() == divider.ForeColor.ToArgb(),
                "Separator must actually render its themed line");
            Check(Contrast(presentation.Style.Text, presentation.Style.Background) >= 4.5 &&
                Contrast(presentation.Style.Text, presentation.Style.Surface) >= 4.5,
                "Panel text and actions must retain readable contrast");
            form.Dispose();
            Check(action.IsDisposed && input.IsDisposed && info.IsDisposed && divider.IsDisposed,
                "Disposal must release all child controls");
            rendered++;
        }
        Check(rendered == 8, $"Expected both themes at four simulated DPI values; got {rendered}");
    }

    internal static void PreserveInput(string _)
    {
        using var form = new Form();
        PanelPresentation.Initialize(form);
        using var scaledFont = new Font(form.Font.FontFamily, form.Font.Size * 2);
        form.Font = scaledFont;
        using var button = new Button { Text = "Action", Enabled = true, TabIndex = 4, AccessibleName = "Action" };
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        foreach (var colors in new[] { (Color.Black, Color.FromArgb(30, 30, 30), Color.White),
                     (Color.White, Color.FromArgb(240, 240, 240), Color.Black) })
        {
            var presentation = PanelPresentation.FromColors(colors.Item1, colors.Item2, colors.Item3);
            presentation.ApplySurface(form);
            Check(form.Font == scaledFont, "Theme refresh must not reset a DPI-scaled form font");
            for (int i = 0; i < 20; i++) presentation.ApplyButton(button);
            button.PerformClick();
        }
        Check(clicks == 2 && button.Enabled && button.TabIndex == 4 && button.AccessibleName == "Action",
            "Repeated styling/theme changes must preserve actions, accessibility and input state");
    }

    private static double Contrast(Color first, Color second)
    {
        static double Luminance(Color c)
        {
            static double Channel(byte b) => b / 255d <= .04045 ? b / 255d / 12.92 : Math.Pow((b / 255d + .055) / 1.055, 2.4);
            return .2126 * Channel(c.R) + .7152 * Channel(c.G) + .0722 * Channel(c.B);
        }
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }
}
