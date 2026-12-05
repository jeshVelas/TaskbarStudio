namespace FloatingDock;

// Small presentation helpers for secondary forms. Native controls retain their input,
// accessibility and focus cues; this does not use the dock's BarButton modality state.
internal sealed record PanelPresentation(StudioStyle Style)
{
    internal const int ContentInset = 10;
    internal const int RowGap = 6;

    internal static PanelPresentation FromColors(Color background, Color surface, Color ink) =>
        new(SystemInformation.HighContrast
            ? new StudioStyle(SystemColors.Control, SystemColors.Control, SystemColors.ControlText,
                SystemColors.ControlText, SystemColors.ControlText, true)
            : new StudioStyle(background, surface, ink, ink, ink, false));

    internal void ApplySurface(Form form)
    {
        form.BackColor = Style.Background;
        form.ForeColor = Style.Text;
    }

    // Called once at construction. Windows may decline the corner hint; native chrome
    // and the normal system close button remain available in either case.
    internal static void Initialize(Form form)
    {
        form.Font = StudioStyle.BodyFont;
        form.HandleCreated += (_, _) => BarAppearance.RequestRoundCorners(form.Handle);
    }

    internal void ApplyButton(Button button)
    {
        button.UseVisualStyleBackColor = Style.HighContrast;
        button.FlatStyle = Style.HighContrast ? FlatStyle.Standard : FlatStyle.Flat;
        button.BackColor = Style.Surface;
        button.ForeColor = Style.Text;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Style.Edge(Style.Surface);
        button.FlatAppearance.MouseOverBackColor = BarAppearance.Mix(Style.Surface, Style.Text, 8);
        button.FlatAppearance.MouseDownBackColor = BarAppearance.Mix(Style.Surface, Style.Text, 16);
    }

    internal void ApplyInput(Control control)
    {
        control.BackColor = Style.Surface;
        control.ForeColor = Style.Text;
    }

    // For the settings dialog's mixed native controls. Reapplying a preview theme
    // changes colors only, retaining values, font scaling, handlers and focus cues.
    internal void ApplyContents(Control container)
    {
        foreach (Control control in container.Controls)
        {
            switch (control)
            {
                case Button button: ApplyButton(button); break;
                case ComboBox or TextBoxBase or PictureBox: ApplyInput(control); break;
                case PanelDivider: control.ForeColor = Style.Edge(Style.Background); break;
                case PanelArtwork: control.ForeColor = Style.Artwork; break;
                default:
                    control.BackColor = Style.Background;
                    control.ForeColor = Style.Text;
                    break;
            }
            ApplyContents(control);
        }
    }

    // FlowLayoutPanel can use a cached ComboBox preferred height even after
    // Windows enforces a taller native font. Reserve the actual control height.
    internal static Panel InputRow(Control input)
    {
        var row = new Panel { Size = input.Size, Margin = input.Margin, TabStop = false };
        input.Margin = Padding.Empty;
        input.Dock = DockStyle.Top;
        row.Controls.Add(input);
        input.SizeChanged += (_, _) => { if (row.Height != input.Height) row.Height = input.Height; };
        return row;
    }

    internal Label Header(string text) => new()
    {
        Text = text, AccessibleName = text, UseMnemonic = false, AutoSize = true,
        ForeColor = Style.Text, BackColor = Color.Transparent, TabStop = false,
        Margin = new Padding(0, 0, 0, RowGap)
    };

    internal FlowLayoutPanel Heading(string text, DockArtwork artwork)
    {
        var row = new FlowLayoutPanel { Name = "panel-heading", AutoSize = true, WrapContents = false,
            Margin = new Padding(0, 0, 0, RowGap), TabStop = false };
        var title = Header(text);
        title.Margin = new Padding(RowGap, 3, 0, 0);
        row.Controls.AddRange([new PanelArtwork(artwork) { ForeColor = Style.Artwork,
            AccessibleName = text, Margin = Padding.Empty }, title]);
        return row;
    }

    internal TableLayoutPanel Body(int rows, int columns = 1)
    {
        var body = new TableLayoutPanel { Name = "panel-body", Dock = DockStyle.Fill, AutoScroll = true,
            Padding = new Padding(ContentInset), ColumnCount = columns, RowCount = rows, TabStop = false };
        for (int i = 0; i < rows; i++)
            body.RowStyles.Add(new(SizeType.AutoSize));
        return body;
    }

    internal Label Information(string name, int width)
    {
        var line = Message("", width);
        line.AccessibleName = name;
        line.Margin = new Padding(0, 0, 0, RowGap);
        return line;
    }

    internal static void SetMessage(Label label, string text, bool error = false)
    {
        label.Text = label.AccessibleDescription = text;
        label.AccessibleRole = error ? AccessibleRole.Alert : AccessibleRole.StaticText;
    }

    internal FlowLayoutPanel Actions(params Button[] buttons)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = Padding.Empty,
            TabStop = false };
        foreach (var button in buttons)
        {
            button.AutoSize = true;
            button.Margin = new Padding(0, 0, RowGap, RowGap);
            ApplyButton(button);
            row.Controls.Add(button);
        }
        return row;
    }

    // Width is specified in logical units before WinForms scales the parent layout.
    // Text remains visible and wraps; no owned Font or Bitmap is allocated.
    internal Label Message(string text, int width, bool error = false) => new()
    {
        Text = text, AccessibleName = text, UseMnemonic = false, AutoSize = true,
        MaximumSize = new Size(width, 0), ForeColor = Style.Text, BackColor = Color.Transparent,
        AccessibleRole = error ? AccessibleRole.Alert : AccessibleRole.StaticText,
        TabStop = false, Margin = new Padding(0, RowGap, 0, RowGap)
    };

    internal PanelDivider Separator() => new() { ForeColor = Style.Edge(Style.Background) };
}

// Own one rendered catalog bitmap per heading, refreshed only for size/color/loading.
// No PNG decoding or bitmap allocation occurs in Paint.
internal sealed class PanelArtwork : Control
{
    private readonly DockArtwork artwork;
    private Bitmap? image;
    private Color renderedInk;

    internal PanelArtwork(DockArtwork artwork)
    {
        this.artwork = artwork;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(24, 24);
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
    }

    protected override async void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RefreshArtwork();
        if (VisualCatalog.Current != null) return;
        await VisualCatalog.Loading;
        if (!IsDisposed && !Disposing && IsHandleCreated) RefreshArtwork();
    }

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); RefreshArtwork(); }
    protected override void OnForeColorChanged(EventArgs e) { base.OnForeColorChanged(e); RefreshArtwork(); }

    private void RefreshArtwork()
    {
        if (IsDisposed || Disposing) return;
        int size = Math.Max(1, Math.Min(Width, Height));
        if (image?.Width == size && renderedInk == ForeColor) return;
        var next = VisualCatalog.Current?.Render(artwork, size, ForeColor);
        image?.Dispose();
        image = next;
        renderedInk = ForeColor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (image != null) e.Graphics.DrawImageUnscaled(image, (Width - image.Width) / 2, (Height - image.Height) / 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { image?.Dispose(); image = null; }
        base.Dispose(disposing);
    }
}

internal sealed class PanelDivider : Control
{
    internal PanelDivider()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        TabStop = false;
        Height = 1;
        Margin = new Padding(0, PanelPresentation.RowGap, 0, PanelPresentation.RowGap);
        AccessibleRole = AccessibleRole.Separator;
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Height = LogicalToDeviceUnits(1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var brush = new SolidBrush(ForeColor);
        e.Graphics.FillRectangle(brush, 0, 0, Width, Height);
    }
}
