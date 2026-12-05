using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using FloatingDock;
using Personalization;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private sealed class SearchPlatform : ISearchPlatform
    {
        public bool SupportsSearch { get; set; } = true;
        internal Func<bool> Status = () => true;
        internal int Error;
        internal ConcurrentQueue<string> Requests = new();
        public bool IndexerRunning() => Status();
        public void Open(string uri)
        {
            Requests.Enqueue(uri);
            if (Error != 0) throw new Win32Exception(Error);
        }
    }

    internal static void SearchService()
    {
        var platform = new SearchPlatform();
        var search = new DocumentSearch(platform);
        SearchResult Submit(string term = "test") => search.SubmitAsync(term, default).GetAwaiter().GetResult();
        Program.Check(Submit("  ") == SearchResult.EmptyQuery, "Empty query submitted");
        platform.SupportsSearch = false;
        Program.Check(Submit() == SearchResult.Unsupported, "Unsupported OS accepted");
        platform.SupportsSearch = true;
        platform.Status = () => false;
        Program.Check(Submit() == SearchResult.ServiceUnavailable, "Stopped indexer accepted");
        platform.Status = () => throw new Win32Exception(1060);
        Program.Check(Submit() == SearchResult.ServiceUnavailable, "Missing service");
        platform.Status = () => true;
        Program.Check(Submit("  café &x=#%  ") == SearchResult.Submitted && platform.Requests.Single() ==
            "search:query=caf%C3%A9%20%26x%3D%23%25&", "Global query escaping or scope restriction");
        foreach (var (error, expected) in new[] { (1155, SearchResult.NoHandler), (5, SearchResult.Denied),
            (1260, SearchResult.Denied), (31, SearchResult.Failed) })
        {
            platform.Error = error;
            Program.Check(Submit() == expected, $"Shell error {error}");
        }
        using var cancel = new CancellationTokenSource();
        platform.Status = () => { cancel.Cancel(); return true; };
        int previous = platform.Requests.Count;
        var task = search.SubmitAsync("test", cancel.Token);
        try { task.GetAwaiter().GetResult(); } catch (OperationCanceledException) { }
        Program.Check(task.IsCanceled && platform.Requests.Count == previous, "Canceled request reached Shell");
    }

    private static void WaitForSearch(Func<bool> condition)
    {
        var timer = Stopwatch.StartNew();
        while (!condition() && timer.ElapsedMilliseconds < 4000) { Application.DoEvents(); Thread.Sleep(10); }
        Program.Check(condition(), "Timed out waiting for search UI");
    }

    internal static void SearchSurface(string dir)
    {
        var platform = new SearchPlatform();
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(), searchPlatform: platform);
        dock.Show();
        dock.Activate();
        Application.DoEvents();
        if (GetForegroundWindow() != dock.Handle)
            throw new WindowIntegrationSmoke.DesktopUnavailable(
                "Search keyboard surface requires an interactively active dock; foreground activation was not forced.");
        var button = Descendants(dock).OfType<Button>().Single(b => b.Name == "document-search");
        var start = dock.ContextMenuStrip!.Items.Cast<ToolStripItem>().Single(i => i.Text?.StartsWith("Inicio") == true);
        Program.Check(!start.Enabled && start.Text!.Contains("tecla Windows"), "Start availability or alternative missing");
        Program.Check(button.AccessibilityObject.Name == "Buscar en Windows" &&
            button.AccessibilityObject.Description!.Contains("Windows Search") && button.Image != null, "Search accessibility");
        var dark = button.ForeColor;
        Edit(dock, true, dialog =>
        {
            SelectTheme(dialog, "minimal-light");
            Program.Check(Descendants(dialog).OfType<Label>().Any(label => label.Text.Contains("descripciones emergentes")),
                "Compact application names are not explained in settings");
        });
        Program.Check(button.Text == "" && button.Image != null && (SystemInformation.HighContrast || dark != button.ForeColor),
            "Icon-only profile or light colors");
        dock.SelectAppBarMode(true);
        Program.Check(dock.IsAppBarRegistered && dock.Bounds.Contains(button.RectangleToScreen(button.ClientRectangle)), "AppBar search bounds");
        button.Focus();
        var firstApplication = Descendants(dock).Single(c => c.Name == "application-zone").Controls.OfType<Button>()
            .First(b => b.Visible);
        Program.Check(Key(button, Keys.Tab) && firstApplication.Focused &&
            Key(firstApplication, Keys.Shift | Keys.Tab) && button.Focused, "Search/application tab order");
        Key(button, Keys.Space, dispatch: true);
        var dialog = dock.OwnedForms.OfType<DocumentSearchForm>().Single();
        var field = Descendants(dialog).OfType<TextBox>().Single();
        Application.DoEvents();
        Program.Check(field.Focused && field.AccessibilityObject.Name!.Contains("Windows") &&
            !((Button)dialog.AcceptButton!).Enabled, "Initial query focus or empty submit");
        platform.Status = () => false;
        field.Text = "test";
        Program.Check(Key(field, Keys.Enter, dispatch: true), "Enter was not handled in the search field");
        WaitForSearch(() => field.AccessibleDescription?.Contains("no está disponible") == true);
        Program.Check(field.Focused && platform.Requests.IsEmpty, "Failed search lost focus or dispatched");
        platform.Status = () => true;
        Program.Check(((Button)dialog.AcceptButton!).Enabled, $"Retry disabled: field length {field.TextLength}, readOnly {field.ReadOnly}");
        Program.Check(Key(field, Keys.Enter, dispatch: true), "Retry Enter was not handled");
        WaitForSearch(() => dialog.IsDisposed);
        Program.Check(platform.Requests.Count == 1, "Retry did not submit exactly once");
        dock.SelectAppBarMode(false);
        button.Focus();
        Key(button, Keys.Enter, dispatch: true);
        var reopened = dock.OwnedForms.OfType<DocumentSearchForm>().Single();
        var fresh = Descendants(reopened).OfType<TextBox>().Single();
        Program.Check(fresh.Text.Length == 0 && Key(fresh, Keys.Escape) && reopened.IsDisposed, "Cancel or query retained");
        dock.Close();
    }

    internal static void CloseDuringSearch(string dir)
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var returned = new ManualResetEventSlim();
        var platform = new SearchPlatform { Status = () =>
        {
            entered.Set();
            bool signaled = release.Wait(TimeSpan.FromSeconds(5));
            returned.Set();
            return signaled;
        } };
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir), searchPlatform: platform);
        dock.Show();
        Descendants(dock).OfType<Button>().Single(b => b.Name == "document-search").PerformClick();
        var dialog = dock.OwnedForms.OfType<DocumentSearchForm>().Single();
        Descendants(dialog).OfType<TextBox>().Single().Text = "test";
        dialog.AcceptButton!.PerformClick();
        try
        {
            WaitForSearch(() => entered.IsSet);
            dock.Close();
            Program.Check(dialog.IsDisposed && dock.IsDisposed, "Pending search prevented close");
        }
        finally { release.Set(); }
        WaitForSearch(() => returned.IsSet);
        Program.Check(platform.Requests.IsEmpty, "Closed dock dispatched a search");
    }
}
