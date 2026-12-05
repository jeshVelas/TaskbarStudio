using Personalization;

namespace FloatingDock;

internal sealed class ThemeSettings : Form
{
    private readonly ComboBox choices = new() { DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 240, AccessibleName = "Tema activo", DisplayMember = nameof(Theme.Name) };
    private readonly ComboBox profiles = new() { DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 240, AccessibleName = "Perfil", DisplayMember = nameof(Profile.Name) };
    private readonly Label compactTilesInfo = new() { Text = "Los nombres de aplicaciones aparecen en sus descripciones emergentes.", AutoSize = true };
    private readonly CheckBox notepad = new() { Text = "Bloc de notas", AutoSize = true };
    private readonly CheckBox calculator = new() { Text = "Calculadora", AutoSize = true };
    private readonly CheckBox explorer = new() { Text = "Explorador", AutoSize = true };
    private readonly Button remove = new() { Text = "&Eliminar…", AutoSize = true };
    private readonly ProfileDraft draft;
    private readonly IconRenderer iconRenderer;
    private PanelPresentation presentation;
    private readonly ComboBox iconApp = new() { DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 116, AccessibleName = "Aplicación del icono" };
    private readonly PictureBox preview = new() { Size = new Size(40, 40), SizeMode = PictureBoxSizeMode.Zoom,
        AccessibleName = "Vista previa del icono", AccessibleRole = AccessibleRole.Graphic };
    private readonly Button restoreIcon = new() { Text = "Res&taurar icono", AutoSize = true };
    private DockIcon SelectedApp => (DockIcon)iconApp.SelectedIndex;
    private bool refreshingProfiles;

    internal ThemeSettings(IReadOnlyList<Theme> available, ProfileDraft draft, IconResources resources, Action save)
    {
        this.draft = draft;
        iconRenderer = new IconRenderer(resources);
        presentation = new(StudioStyle.From(available.FirstOrDefault(t => t.Id == draft.Selected.ThemeId) ?? ThemeCatalog.Default));
        Text = AccessibleName = "Configuración del dock";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        PanelPresentation.Initialize(this);
        presentation.ApplySurface(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        ClientSize = new Size(480, 650);
        var content = new FlowLayoutPanel { Name = "settings-content", AutoScroll = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(PanelPresentation.ContentInset), Dock = DockStyle.Fill };
        content.Controls.Add(presentation.Heading("Configuración del dock", DockArtwork.Settings));
        content.Controls.Add(presentation.Header("Perfiles"));
        content.Controls.Add(PanelPresentation.InputRow(profiles));
        var create = new Button { Text = "&Crear…", AutoSize = true };
        var rename = new Button { Text = "&Renombrar…", AutoSize = true };
        var manage = presentation.Actions(create, rename, remove);
        manage.MaximumSize = new Size(430, 0);
        content.Controls.Add(manage);
        var profileDivider = presentation.Separator();
        profileDivider.Width = 430;
        content.Controls.Add(profileDivider);
        content.Controls.Add(presentation.Header("Apariencia"));
        content.Controls.Add(new Label { Text = "&Tema", AutoSize = true });
        var repeatedNames = available.GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        choices.FormattingEnabled = true;
        choices.Format += (_, e) =>
        {
            if (e.ListItem is Theme item && repeatedNames.Contains(item.Name))
                e.Value = $"{item.Name} ({item.Id})";
        };
        choices.Items.AddRange(available.ToArray());
        content.Controls.Add(PanelPresentation.InputRow(choices));
        compactTilesInfo.MaximumSize = new Size(430, 0);
        compactTilesInfo.UseMnemonic = false;
        content.Controls.Add(compactTilesInfo);
        var tray = new CheckBox { Name = "show-tray-icon", Size = new Size(430, 48), Checked = draft.ShowTrayIcon,
            Text = "Mostrar icono de Taskbar Studio en la &bandeja del sistema",
            AccessibleDescription = "Preferencia para todos los perfiles. Permite mostrar, ocultar y cerrar el dock desde la bandeja." };
        content.Controls.Add(tray);
        var shortcuts = new GroupBox { Text = "Accesos directos", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var checks = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true,
            MaximumSize = new Size(430, 0) };
        checks.Controls.AddRange([notepad, calculator, explorer]);
        shortcuts.Controls.Add(checks);
        content.Controls.Add(shortcuts);
        foreach (var check in new[] { notepad, calculator, explorer })
            check.CheckedChanged += (_, _) => UpdateShortcutChoices();

        var iconGroup = new GroupBox { Text = "Icono de la aplicación", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var iconRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true,
            MaximumSize = new Size(430, 0) };
        var chooseIcon = new Button { Text = "&Seleccionar…", AutoSize = true, AccessibleName = "Seleccionar icono" };
        iconApp.Items.AddRange(["Bloc de notas", "Calculadora", "Explorador"]);
        iconApp.SelectedIndex = 0;
        iconRow.Controls.AddRange([PanelPresentation.InputRow(iconApp), preview, chooseIcon, restoreIcon]);
        iconGroup.Controls.Add(iconRow);
        content.Controls.Add(iconGroup);
        iconApp.SelectedIndexChanged += (_, _) => UpdatePreview();
        choices.SelectedIndexChanged += (_, _) => UpdatePreview();
        restoreIcon.Click += (_, _) => { draft.SetIcon(SelectedApp, null); UpdatePreview(); };
        chooseIcon.Click += (_, _) =>
        {
            using var picker = new OpenFileDialog { Title = "Seleccionar icono local",
                Filter = "Imágenes PNG e ICO (*.png;*.ico)|*.png;*.ico", DereferenceLinks = false, RestoreDirectory = true };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            try { ImportIcon(picker.FileName); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            { MessageBox.Show(this, ex.Message, "No se pudo importar el icono"); }
        };
        RefreshProfiles();
        profiles.SelectedIndexChanged += (_, _) =>
        {
            if (!refreshingProfiles && profiles.SelectedItem != null) SwitchProfile();
        };
        create.Click += (_, _) => EditName(createNew: true);
        rename.Click += (_, _) => EditName(createNew: false);
        remove.Click += (_, _) =>
        {
            if (MessageBox.Show(this, $"¿Eliminar el perfil «{draft.Selected.Name}» al aplicar?", "Eliminar perfil",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            draft.DeleteSelected();
            RefreshProfiles();
        };
        var apply = new Button { Text = "Aplicar", AutoSize = true };
        apply.Click += (_, _) =>
        {
            try
            {
                CaptureOptions();
                draft.ShowTrayIcon = tray.Checked;
                save();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                MessageBox.Show(this, ex.Message, "No se pudieron guardar los perfiles");
            }
        };
        var cancel = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        var actions = presentation.Actions(apply, cancel);
        var actionDivider = presentation.Separator();
        actionDivider.Width = 430;
        content.Controls.Add(actionDivider);
        content.Controls.Add(actions);
        Controls.Add(content);
        UpdatePreview();
        AcceptButton = apply;
        CancelButton = cancel;
        Shown += async (_, _) =>
        {
            MaximumSize = Screen.FromControl(this).WorkingArea.Size;
            profiles.Focus();
            if (VisualCatalog.Current != null) { UpdatePreview(); return; }
            await VisualCatalog.Loading;
            if (!Disposing && !IsDisposed) UpdatePreview();
        };
        DpiChanged += (_, _) =>
        {
            MaximumSize = Screen.FromControl(this).WorkingArea.Size;
            UpdatePreview();
        };
    }

    private void CaptureOptions() => draft.Configure(((Theme)choices.SelectedItem!).Id, draft.Selected.ShowLabels,
        new DockShortcuts(notepad.Checked, calculator.Checked, explorer.Checked));

    private void SwitchProfile()
    {
        CaptureOptions();
        draft.Select(((Profile)profiles.SelectedItem!).Id);
        ShowOptions();
    }

    private void RefreshProfiles()
    {
        refreshingProfiles = true;
        profiles.Items.Clear();
        profiles.Items.AddRange(draft.Profiles.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToArray());
        profiles.SelectedItem = draft.Selected;
        refreshingProfiles = false;
        ShowOptions();
    }

    private void ShowOptions()
    {
        var p = draft.Selected;
        choices.SelectedItem = choices.Items.Cast<Theme>().FirstOrDefault(t => t.Id == p.ThemeId) ?? ThemeCatalog.Default;
        notepad.Checked = p.Shortcuts.Notepad;
        calculator.Checked = p.Shortcuts.Calculator;
        explorer.Checked = p.Shortcuts.Explorer;
        remove.Enabled = p.Id != Profile.DefaultId;
        UpdatePreview();
    }

    internal void ImportIcon(string path)
    {
        var pixels = IconImage.Import(path);
        draft.SetIcon(SelectedApp, pixels);
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (choices.SelectedItem is not Theme selectedTheme) return;
        presentation = new(StudioStyle.From(selectedTheme));
        presentation.ApplySurface(this);
        presentation.ApplyContents(this);
        var previous = preview.Image;
        preview.BackColor = StudioStyle.From(selectedTheme).Surface;
        preview.Image = iconRenderer.Render(SelectedApp, draft.Selected, selectedTheme, LogicalToDeviceUnits(40), draft);
        previous?.Dispose();
        restoreIcon.Enabled = draft.Selected.Icons.Get(SelectedApp) != null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            preview.Image?.Dispose();
            preview.Image = null;
        }
        base.Dispose(disposing);
    }

    // Keep at least one launcher reachable, including during keyboard editing.
    private void UpdateShortcutChoices()
    {
        notepad.Enabled = !notepad.Checked || calculator.Checked || explorer.Checked;
        calculator.Enabled = !calculator.Checked || notepad.Checked || explorer.Checked;
        explorer.Enabled = !explorer.Checked || notepad.Checked || calculator.Checked;
    }

    private void EditName(bool createNew)
    {
        using var prompt = new Form { Text = createNew ? "Crear perfil" : "Renombrar perfil",
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog,
            AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent };
        presentation.ApplySurface(prompt);
        PanelPresentation.Initialize(prompt);
        var body = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(PanelPresentation.ContentInset) };
        var input = new TextBox { AccessibleName = "Nombre del perfil", Width = 240, MaxLength = 64,
            Text = createNew ? "" : draft.Selected.Name };
        var ok = new Button { Text = "Aceptar", AutoSize = true };
        var cancel = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) =>
        {
            try
            {
                CaptureOptions();
                if (createNew) draft.Create(input.Text.Trim());
                else draft.Rename(input.Text.Trim());
                prompt.DialogResult = DialogResult.OK;
            }
            catch (InvalidDataException ex) { MessageBox.Show(prompt, ex.Message, prompt.Text); input.Focus(); }
        };
        var buttons = presentation.Actions(ok, cancel);
        body.Controls.AddRange([presentation.Header(prompt.Text), new Label { Text = "&Nombre", AutoSize = true }, input, buttons]);
        prompt.Controls.Add(body);
        presentation.ApplyContents(prompt);
        prompt.AcceptButton = ok;
        prompt.CancelButton = cancel;
        prompt.Shown += (_, _) => { input.Focus(); input.SelectAll(); };
        if (prompt.ShowDialog(this) == DialogResult.OK) RefreshProfiles();
    }
}
