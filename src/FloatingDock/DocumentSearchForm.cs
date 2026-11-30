namespace FloatingDock;

internal sealed class DocumentSearchForm : Form
{
    private readonly TextBox query = new() { Dock = DockStyle.Fill, MaxLength = 512,
        AccessibleName = "Texto que buscar en Documentos", TabIndex = 0 };
    private readonly Button submit = new() { Text = "&Buscar", AutoSize = true, Enabled = false, TabIndex = 0 };
    private readonly Button cancel = new() { Text = "&Cancelar", AutoSize = true, TabIndex = 1 };
    private readonly Label status = new() { AutoSize = true, Visible = false, AccessibleRole = AccessibleRole.Alert };
    private readonly CancellationTokenSource lifetime = new();
    private readonly DocumentSearch search;
    private bool pending;

    internal DocumentSearchForm(DocumentSearch search)
    {
        this.search = search;
        Text = "Buscar en Documentos";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(12),
            ColumnCount = 1, GrowStyle = TableLayoutPanelGrowStyle.AddRows };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
        layout.Controls.Add(new Label { Text = "Texto que buscar en Documentos", AutoSize = true });
        layout.Controls.Add(query);
        status.MaximumSize = new Size(310, 0);
        layout.Controls.Add(status);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, TabIndex = 1 };
        actions.Controls.AddRange([submit, cancel]);
        layout.Controls.Add(actions);
        Controls.Add(layout);
        AcceptButton = submit;
        CancelButton = cancel;
        cancel.Click += (_, _) => Close();
        submit.Click += async (_, _) => await SubmitAsync();
        query.TextChanged += (_, _) => submit.Enabled = !pending && !string.IsNullOrWhiteSpace(query.Text);
        Shown += (_, _) => query.Focus();
    }

    internal void SetColors(Color background, Color surface, Color ink)
    {
        BackColor = background;
        ForeColor = ink;
        query.BackColor = surface;
        query.ForeColor = ink;
        foreach (var button in new[] { submit, cancel })
        {
            button.UseVisualStyleBackColor = SystemInformation.HighContrast;
            button.BackColor = surface;
            button.ForeColor = ink;
        }
    }

    private async Task SubmitAsync()
    {
        if (pending || !submit.Enabled) return;
        pending = true;
        submit.Enabled = false;
        query.ReadOnly = true;
        var token = lifetime.Token;
        try
        {
            var result = await search.SubmitAsync(query.Text, token).ConfigureAwait(false);
            if (token.IsCancellationRequested) return;
            await InvokeAsync(() => { if (!token.IsCancellationRequested) ShowResult(result); }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (InvalidOperationException) when (token.IsCancellationRequested) { }
    }

    private void ShowResult(SearchResult result)
    {
        if (result == SearchResult.Submitted) { Close(); return; }
        string message = result switch
        {
            SearchResult.Unsupported => "La búsqueda del dock requiere Windows 11.",
            SearchResult.ServiceUnavailable => "Windows Search no está disponible.",
            SearchResult.FolderUnavailable => "La carpeta Documentos no está disponible.",
            SearchResult.NoHandler => "Windows no tiene un controlador disponible para search-ms.",
            SearchResult.Denied => "Windows denegó la búsqueda. Comprueba los permisos o las directivas.",
            SearchResult.EmptyQuery => "Escribe un término de búsqueda.",
            _ => "Windows no pudo abrir la búsqueda en el Explorador."
        };
        status.Text = query.AccessibleDescription = message;
        status.Visible = true;
        query.ReadOnly = false;
        pending = false;
        submit.Enabled = !string.IsNullOrWhiteSpace(query.Text);
        query.Focus();
        AccessibilityNotifyClients(AccessibleEvents.SystemAlert, -1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            lifetime.Cancel();
            lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}
