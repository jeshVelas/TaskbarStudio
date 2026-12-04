using Personalization;

namespace FloatingDock;

internal sealed record StudioStyle(Color Background, Color Surface, Color Text, Color Divider, Color Artwork, bool HighContrast)
{
    internal const int CornerRadius = 9;
    internal const int TilePadding = 6;
    internal const int CompactButtonWidth = 34;
    internal const int CalendarIconSize = 18;
    internal static Font BodyFont => Control.DefaultFont;
    internal static ToolTip CreateToolTip() => new() { ShowAlways = true, InitialDelay = 500, ReshowDelay = 100, AutoPopDelay = 7000 };

    internal static StudioStyle From(Theme theme)
    {
        if (SystemInformation.HighContrast)
            return new(SystemColors.Control, SystemColors.Control, SystemColors.ControlText,
                SystemColors.ControlText, SystemColors.ControlText, true);
        var colors = theme.Colors;
        var text = ColorTranslator.FromHtml(colors.Text);
        var artwork = theme.Id switch
        {
            "minimal-dark" => Color.FromArgb(194, 220, 249),
            "minimal-light" => Color.FromArgb(39, 79, 118),
            _ => text
        };
        return new(ColorTranslator.FromHtml(colors.Background), ColorTranslator.FromHtml(colors.Button), text,
            ColorTranslator.FromHtml(colors.Border), artwork, false);
    }

    internal static Padding Margin(int gap) => new(gap / 2, gap / 2, gap - gap / 2, gap - gap / 2);

    internal Color Edge(Color surface) => BarAppearance.Mix(surface, Divider, 32);

    internal void Apply(BarButton button, Color surface, Padding margin)
    {
        button.FlatStyle = HighContrast ? FlatStyle.Standard : FlatStyle.Flat;
        button.UseVisualStyleBackColor = HighContrast;
        button.BackColor = surface;
        button.ForeColor = Text;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = BarAppearance.Mix(surface, Text, 10);
        button.FlatAppearance.MouseDownBackColor = BarAppearance.Mix(surface, Text, 22);
        button.SetOutline(Background, Edge(surface));
        button.Margin = margin;
    }
}
