using Personalization;

namespace FloatingDock;

internal sealed record StudioStyle(Color Background, Color Surface, Color Text, Color Divider, Color Artwork, bool HighContrast)
{
    internal const int CornerRadius = 6;
    internal const int TilePadding = 2;
    internal const int CompactButtonWidth = 44;
    internal const int CompactIconSize = 24;
    internal const int DockItemGap = 4;
    internal const int CapsuleGap = 8;
    internal const int CapsulePadding = 5;
    internal const int DockOuterPadding = 3;
    internal const int CapsuleCornerRadius = 15;
    internal const int ClockButtonWidth = 96;
    internal const int CalendarIconSize = 18;
    internal const int AppBarIconSize = 18;
    internal const int LabelGutter = 12;
    internal static Font BodyFont => Control.DefaultFont;
    internal static ToolTip CreateToolTip() => new() { ShowAlways = true, InitialDelay = 500, ReshowDelay = 100, AutoPopDelay = 7000 };
    internal Color ActiveIndicator => Text;
    internal Color OpenIndicator => BarAppearance.Mix(Surface, Text, 76);
    internal Color MinimizedIndicator => BarAppearance.Mix(Surface, Text, 50);
    internal Color FocusIndicator
    {
        get
        {
            if (!HighContrast) return Artwork;
            Color best = SystemColors.Highlight;
            double bestContrast = Contrast(best, Surface);
            foreach (var candidate in new[] { SystemColors.HighlightText, SystemColors.ControlText,
                         SystemColors.WindowText, Color.White, Color.Black })
            {
                double contrast = Contrast(candidate, Surface);
                if (contrast <= bestContrast) continue;
                best = candidate;
                bestContrast = contrast;
            }
            return best;
        }
    }

    private static double Contrast(Color first, Color second)
    {
        static double Luminance(Color color)
        {
            static double Channel(byte value)
            {
                double normalized = value / 255d;
                return normalized <= .04045 ? normalized / 12.92 : Math.Pow((normalized + .055) / 1.055, 2.4);
            }
            return .2126 * Channel(color.R) + .7152 * Channel(color.G) + .0722 * Channel(color.B);
        }
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }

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
            "minimal-light" => text,
            _ => text
        };
        return new(ColorTranslator.FromHtml(colors.Background), ColorTranslator.FromHtml(colors.Button), text,
            ColorTranslator.FromHtml(colors.Border), artwork, false);
    }

    internal static Padding Margin(int gap) => new(gap / 2, gap / 2, gap - gap / 2, gap - gap / 2);

    internal Color Edge(Color surface) => BarAppearance.Mix(surface, Divider, 32);

    internal Color GroupSurface(bool active) => Background;

    internal void Apply(BarButton button, Color surface, Padding margin)
    {
        button.FlatStyle = HighContrast ? FlatStyle.Standard : FlatStyle.Flat;
        button.UseVisualStyleBackColor = HighContrast;
        button.BackColor = surface;
        button.ForeColor = Text;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = BarAppearance.Mix(surface, Text, 8);
        button.FlatAppearance.MouseDownBackColor = BarAppearance.Mix(surface, Text, 16);
        // Buttons share the capsule surface; transient hover, focus and window-state
        // indicators provide emphasis without a permanent tile outline.
        button.SetOutline(surface, surface);
        button.Margin = margin;
    }
}
