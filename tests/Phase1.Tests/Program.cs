using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Personalization;
using AppBarSupport;

namespace Phase1.Tests;

internal static partial class Program
{
    private static int passed;
    private static readonly string Example = JsonSerializer.Serialize(ThemeCatalog.Default,
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

    internal static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Test(string name, Action<string> body)
    {
        var temp = Directory.CreateTempSubdirectory("taskbar-theme-test-");
        try { body(temp.FullName); Console.WriteLine("PASS " + name); passed++; }
        catch (WindowIntegrationSmoke.DesktopUnavailable ex)
        {
            Console.Error.WriteLine($"BLOCKED {name}: {ex.Message}");
            if (Environment.ExitCode == 0) Environment.ExitCode = 2;
        }
        catch (InvalidOperationException ex) when (ex.Message == "Windows taskbar unavailable.")
        {
            Console.Error.WriteLine($"BLOCKED {name}: {ex.Message}");
            if (Environment.ExitCode == 0) Environment.ExitCode = 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL {name}: {ex}");
            Environment.ExitCode = 1;
        }
        finally { temp.Delete(recursive: true); }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is InvalidDataException or JsonException) { return; }
        throw new Exception("Invalid data was accepted.");
    }

    private static Theme Parse(string json) => ThemeCatalog.Parse(Encoding.UTF8.GetBytes(json));

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.SequenceEqual(["--window-filter"]))
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Observed shell popup, structural policy and legitimate application roots", _ => AuxiliaryClassification());
            Test("Auxiliary windows excluded from initial snapshots and every event reconciliation", _ => AuxiliaryReconciliation());
            Test("Native owner/noactivate metadata and action revalidation agree", _ => AuxiliaryNativeMetadata());
            Test("Dock groups/indicators survive menus, dialogs, focus and rapid lifetimes", DockSmoke.AuxiliaryDock);
            TestWindowTracker();
            TestWindowActions();
            return;
        }
        if (args.SequenceEqual(["--battery-desktop"]))
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Desktop AC, absent/unknown batteries, read failure and UPS-like reports", _ => DockSmoke.BatteryDesktopStates());
            Test("Desktop hidden input, exact layout and native regions across themes/modes/DPI", DockSmoke.BatteryDesktopLayout);
            Test("Desktop/laptop transitions, stale state, suspend/resume and resource lifetime", DockSmoke.BatteryDesktopTransitions);
            Test("Desktop native Tab skips battery and laptop keyboard remains available", DockSmoke.BatteryDesktopKeyboard);
            return;
        }
        if (args.SequenceEqual(["--battery"]))
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Battery native structure, flags, percentages and unknown values", _ => DockSmoke.BatteryValues());
            Test("Power monitor transitions, read errors, throttling, suspend and cleanup", _ => DockSmoke.BatteryMonitor());
            Test("Battery indicator, panel, native regions, themes and simulated DPI", DockSmoke.BatterySurface);
            Test("Power broadcasts, coalescing, handle recreation and dock shutdown", DockSmoke.BatteryLifetime);
            Test("Battery coexistence with dock panels, settings and both modes", DockSmoke.BatteryCoexistence);
            Test("Battery native keyboard activation, focus and Escape", DockSmoke.BatteryKeyboard);
            Test("GetSystemPowerStatus and notification registration (native read only)", DockSmoke.BatteryNative);
            return;
        }
        if (args.SequenceEqual(["--capsule-transparency"]))
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Native capsule region, gaps, DPI, themes, modes and positioning", DockSmoke.CapsuleTransparency);
            Test("Native mouse targets and compositing over an isolated test window", DockSmoke.CapsuleMouseTargets);
            Test("Event-driven region reuse, handle recreation and GDI cleanup", DockSmoke.CapsuleRegionLifetime);
            return;
        }
        if (args.SequenceEqual(["--profiles"]))
        {
            TestProfiles();
            TestIcons();
            return;
        }
        if (args is ["--settings-panels"] or ["--settings-panels", _])
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Settings and calendar across themes, scroll and four simulated DPI values",
                dir => DockSmoke.SettingsPanels(dir, args.Length == 2 ? args[1] : null));
            Test("Profile creation, rename, cancellation, selection and recovery", DockSmoke.Profiles);
            Test("Custom icon import, restore, cancellation and independent restart", DockSmoke.Icons);
            Test("Theme configuration apply, cancel and reopen", DockSmoke.Run);
            Test("Native profile deletion confirmation and default protection", DockSmoke.ProfileDeletion);
            return;
        }
        if (args is ["--panel-visual"] or ["--panel-visual", _])
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Secondary panel surfaces, messages, separators and disposal across themes/simulated DPI", PanelPresentationSmoke.Render);
            Test("Repeated panel styling preserves native actions and accessibility", PanelPresentationSmoke.PreserveInput);
            Test("Audio and Connections layout, messages and native controls across themes/simulated DPI",
                dir => DockSmoke.SecondaryPanels(dir, args.Length == 2 ? args[1] : null));
            return;
        }
        if (args.SequenceEqual(["--catalog-resource-smoke"]))
        {
            var assembly = typeof(FloatingDock.VisualCatalog).Assembly;
            string[] resourceNames = assembly.GetManifestResourceNames();
            string[] catalogResources = resourceNames.Where(name => name.StartsWith("FloatingDock.Artwork.Taskbar.", StringComparison.Ordinal) ||
                name.StartsWith("FloatingDock.Artwork.App.", StringComparison.Ordinal) ||
                name.StartsWith("FloatingDock.Artwork.Volume.", StringComparison.Ordinal)).ToArray();
            int taskbar = catalogResources.Count(name => name.StartsWith("FloatingDock.Artwork.Taskbar.", StringComparison.Ordinal));
            int apps = catalogResources.Count(name => name.StartsWith("FloatingDock.Artwork.App.", StringComparison.Ordinal));
            int volume = catalogResources.Count(name => name.StartsWith("FloatingDock.Artwork.Volume.", StringComparison.Ordinal));
            bool full = taskbar == 16 && apps == 32 && volume == 13;
            bool fallback = taskbar == 0 && apps == 0 && volume == 0;
            Check(full || fallback, $"Catalog must be complete LocalFull or explicit PublicFallback; got {taskbar}/{apps}/{volume}");
            Check(new[] { "02_busqueda", "04_explorador_archivos", "07_ajustes", "12_calendario", "13_wifi", "15_volumen" }
                .All(name => resourceNames.Contains($"FloatingDock.Artwork.{name}.png", StringComparer.Ordinal)),
                "Published fallback artwork is incomplete");
            var catalog = FloatingDock.VisualCatalog.Load(name => assembly.GetManifestResourceStream(
                $"FloatingDock.Artwork.{name}.png"));
            foreach (FloatingDock.DockArtwork artwork in Enum.GetValues<FloatingDock.DockArtwork>())
            {
                using var image = catalog.Render(artwork, 24, System.Drawing.Color.White);
                Check(image is { Width: 24, Height: 24 }, $"Runtime catalog could not render {artwork}");
            }
            using (var speaker = catalog.RenderVolume(24, System.Drawing.Color.White, 63, false))
                Check(speaker is { Width: 24, Height: 24 }, "Runtime catalog could not render volume fallback");
            using var notepad = catalog.RenderLauncher(Personalization.DockIcon.Notepad, 24, System.Drawing.Color.White);
            Check(full ? notepad is { Width: 24, Height: 24 } : notepad is null,
                "Launcher rendering did not match the selected catalog mode");
            Console.WriteLine($"PASS {(full ? "LocalFull" : "PublicFallback")} catalog resource mode ({taskbar}/{apps}/{volume})");
            return;
        }
        if (args is ["--measure-visual" or "--visual"] or ["--visual", _])
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args[0] == "--measure-visual")
            {
                Test("Dock startup, theme changes and close", DockSmoke.MeasureVisual);
                Test("Open a two-window group", WindowIntegrationSmoke.MeasureGroupPicker);
            }
            else
            {
                Test("Embedded artwork, fallbacks, alpha, contrast and DPI",
                    dir => DockSmoke.VisualResources(dir, args.Length == 2 ? args[1] : null));
                Test("Dock artwork across themes, groups, modes, focus and disposal",
                    dir => DockSmoke.VisualSurface(dir, args.Length == 2 ? args[1] : null));
            }
            return;
        }
        if (args is ["--connections" or "--connections-read-only" or "--measure-connections"])
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args[0] == "--connections-read-only") Test("Windows, session, panel and dock link states (read only)", DockSmoke.ReadConnections);
            else if (args[0] == "--measure-connections") Test("Idle connections panel and cleanup", DockSmoke.MeasureConnections);
            else
            {
                Test("Native WLAN records, SSIDs, saved profiles and duplicates", _ => DockSmoke.NetworkList());
                Test("Dock link badges, default adapter, focus geometry and session lifetime", DockSmoke.LinkPresentation);
                Test("Adapters, events, selection, revalidation, connection results and cleanup", _ => DockSmoke.NetworkSession());
                Test("Keyboard, coexistence, location, themes, profiles and both dock modes", DockSmoke.NetworkSurface);
            }
            return;
        }
        if (args.SequenceEqual(["--grouping"]))
        {
            TestApplicationGroups();
            Console.WriteLine($"{passed} grouping tests passed.");
            return;
        }
        if (args.SequenceEqual(["--grouping-observe"]))
        {
            ObserveDesktopGroups();
            return;
        }
        if (args is ["--window-action-target", string title])
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using var target = new Form { Text = title, Width = 360, Height = 150, ShowInTaskbar = true,
                StartPosition = FormStartPosition.CenterScreen };
            Application.Run(target);
            return;
        }
        if (args.SequenceEqual(["--window-action-live"]))
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Real Win32 activation, minimize, restore and stale-window handling", WindowActionLiveSmoke.Run);
            return;
        }
        if (args.SequenceEqual(["--resource-smoke"]))
        {
            TestTrackerResources();
            Test("Native snapshot skips the dock's own UI thread", _ => CheckOwnWindowQuery());
            Test("Icon lookup stops between native messages", _ => CheckIconCancellation());
            Test("Closing cancels a queued window action", WindowIntegrationSmoke.QueuedActionAtClose);
            return;
        }
        if (args.SequenceEqual(["--measure-profile-appbar"]))
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Temporary profile and real Shell work-area recovery", DockSmoke.MeasureProfileAppBar);
            return;
        }
        if (args.SequenceEqual(["--appbar-mode-smoke"]))
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Test("Brief AppBar-mode layout transition with simulated Shell reservation", DockPositionModeTests.GraphicalSmoke);
            return;
        }
        if (args is ["--audio" or "--audio-read-only" or "--measure-audio" or "--tray" or "--tray-shell" or "--measure-tray"] || args.SequenceEqual(["--windows-settings"]) || args.SequenceEqual(["--clock-appbar-live"]) || args.SequenceEqual(["--clock-calendar"]) || args.SequenceEqual(["--system-access"]) || args.SequenceEqual(["--dock-smoke"]) || args.SequenceEqual(["--group-smoke"]) || args.SequenceEqual(["--window-integration"]) ||
            args.SequenceEqual(["--launch-smoke"]) || args is ["--verify-reopened-icon", _])
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 2) { DockSmoke.VerifyReopenedIcon(args[1]); return; }
            if (args[0] == "--audio")
            {
                Test("Master volume, mute, callbacks, endpoint changes and failures", _ => DockSmoke.AudioLogic());
                Test("Rapid input, stale targets, pending writes and MTA cleanup", _ => DockSmoke.AudioQueue());
                Test("Audio panel keyboard, themes, profiles, positioning and shutdown", DockSmoke.AudioSurface);
                return;
            }
            if (args[0] == "--audio-read-only")
            {
                Test("Read-only Core Audio observation", _ => DockSmoke.ReadAudio());
                return;
            }
            if (args[0] == "--measure-audio")
            {
                Test("Read-only audio panel resource samples", DockSmoke.MeasureAudio);
                return;
            }
            if (args[0] == "--tray")
            {
                Test("Global tray preference defaults, migration, persistence and stale edits", DockSmoke.TrayPreference);
                Test("Tray settings, keyboard menu, profiles, visibility and cleanup", DockSmoke.TraySurface);
                Test("Hide, renegotiate, retry and exit with simulated AppBar", DockSmoke.TrayAppBar);
                Test("Exit from tray while settings are open", DockSmoke.TrayExitFromSettings);
                return;
            }
            if (args[0] == "--tray-shell")
            {
                Test("Own Shell icon disappears and recovers on targeted TaskbarCreated", DockSmoke.TrayShell);
                return;
            }
            if (args[0] == "--measure-tray")
            {
                Test("Brief tray CPU and memory samples", DockSmoke.MeasureTray);
                return;
            }
            if (args[0] == "--windows-settings")
            {
                Test("Settings allowlist, Shell errors, duplicate suppression and retry", _ => DockSmoke.SettingsDispatch());
                Test("Settings menu keyboard, accessibility, themes, AppBar and other dock tools", DockSmoke.SettingsSurface);
                Test("Closing the dock cancels queued Settings dispatch and releases the menu", DockSmoke.SettingsClose);
                return;
            }
            if (args[0] == "--clock-appbar-live")
            {
                Test("Clock in actual Shell reservation and return to floating layout", DockSmoke.LiveAppBarClock);
                return;
            }
            if (args[0] == "--clock-calendar")
            {
                Test("Regional clock, minute boundaries, late delivery and timer disposal", _ => DockSmoke.ClockMinutes());
                Test("Clock broadcasts, keyboard calendar, AppBar, themes and shutdown", DockSmoke.ClockCalendar);
                Test("Two centered AppBar clock rows across regional formats, themes, widths and DPI", DockSmoke.AppBarClockPixels);
                Test("System local date and time in the dock and native calendar", DockSmoke.LiveClock);
                return;
            }
            if (args[0] == "--system-access")
            {
                Test("Global Windows Search protocol, encoding, service and policy errors", _ => DockSmoke.SearchService());
                Test("Search keyboard access, themes, profile, AppBar and error recovery", DockSmoke.SearchSurface);
                Test("Closing the dock cancels a pending search before Shell dispatch", DockSmoke.CloseDuringSearch);
                return;
            }
            if (args[0] == "--group-smoke")
            {
                Test("Accessible group states, rendered contrast and selector keyboard focus", WindowIntegrationSmoke.GroupAccessibility);
                Test("Pinned groups, keyboard selector, stale instances and AppBar", WindowIntegrationSmoke.PinnedGroups);
                Test("Temporary groups, 17 members, unknown identities and cleanup", WindowIntegrationSmoke.Run);
                Test("Profile changes and pinned group order", DockSmoke.Profiles);
                Test("Customized group icons and themes", DockSmoke.Icons);
                Test("Floating surface keyboard, placement and overflow", DockSmoke.Surface);
                return;
            }
            if (args[0] == "--launch-smoke") { Test("Open the three Windows applications from the bar", DockSmoke.RealLaunch); return; }
            if (args[0] == "--window-integration")
            {
                Test("Live window items, state indicators, own-process exclusion and dock shutdown", WindowIntegrationSmoke.Run);
                return;
            }
            Test("Dock selection, cancellation, live styling and reopen", DockSmoke.Run);
            Test("Profile selector creation, rename, cancel, live shortcuts and restart", DockSmoke.Profiles);
            Test("Icon preview, cancel, live replacement, profile switch, reopen and restore", DockSmoke.Icons);
            Test("Live window items, state indicators, own-process exclusion and dock shutdown", WindowIntegrationSmoke.Run);
            Test("Borderless bar, compact layouts, keyboard, drag, close and desktop isolation", DockSmoke.Surface);
            return;
        }
        Test("Embedded default, independent profile and second theme", dir =>
        {
            var catalog = new ThemeCatalog(dir);
            Check(ThemeCatalog.Default.Name == "Minimal Dark" && catalog.Available().Count == 2, "Built-ins");
            Check(catalog.Resolve(Profile.Default()) == Parse(Example), "Default theme");
            Check(catalog.Load("minimal-light").Layout != ThemeCatalog.Default.Layout, "Distinct layout");
            Check(!Directory.EnumerateFileSystemEntries(dir).Any(), "Read created files");
        });
        Test("Invalid JSON, unknown fields, duplicates, versions and nulls", _ =>
        {
            foreach (var bad in new[] { "{}", "null", "{", Example + "{}", Example.Replace("\"version\":1", "\"version\":2"),
                Example.Replace("\"id\":", "\"id\":\"one\",\"id\":"), Example.Replace("\"colors\":{", "\"colors\":null,\"other\":{"),
                Example.Replace("\"name\":", "\"command\":\"calc.exe\",\"name\":"),
                Example.Replace("\"name\":", "\"iconPath\":\"../file\",\"name\":") })
                Reject(() => Parse(bad));
            foreach (var key in new[] { "name", "layout", "colors", "id" })
            {
                var json = JsonNode.Parse(Example)!.AsObject();
                json[key] = null;
                Reject(() => Parse(json.ToJsonString()));
                json.Remove(key);
                Reject(() => Parse(json.ToJsonString()));
            }
        });
        Test("RGB colors and numeric limits on all dimensions", _ =>
        {
            foreach (var color in new[] { "red", "#123", "#12345Z", "#12345678" })
            {
                var json = JsonNode.Parse(Example)!;
                json["colors"]!["background"] = color;
                Reject(() => Parse(json.ToJsonString()));
            }
            foreach (var (key, min, max) in new[] { ("iconSize",16,48), ("buttonWidth",56,144),
                ("padding",0,16), ("gap",0,16), ("bottomMargin",0,32) })
            {
                var json = JsonNode.Parse(Example)!;
                foreach (int value in new[] { min - 1, min, max, max + 1 })
                {
                    json["layout"]![key] = value;
                    if (value < min || value > max) Reject(() => Parse(json.ToJsonString()));
                    else Parse(json.ToJsonString());
                }
            }
        });
        Test("Unsafe identifiers rejected before IO", dir =>
        {
            var catalog = new ThemeCatalog(dir);
            var profiles = new ProfileStore(dir);
            foreach (var id in new[] { "", "../escape", @"..\escape", @"C:\Windows", @"\\server\file",
                "https://site", "theme:stream", "theme.json", "name ", new string('x',49) })
            {
                Reject(() => catalog.Load(id));
                Reject(() => profiles.Load(id));
                Reject(() => profiles.Save(new Profile(1, id, "minimal-dark")));
                Reject(() => profiles.Save(new Profile(1, "default", id)));
            }
            Check(!Directory.EnumerateFileSystemEntries(dir).Any(), "Unsafe write");
        });
        Test("Local JSON discovery, reserved IDs and safe fallback", dir =>
        {
            var catalog = new ThemeCatalog(dir);
            var themes = Directory.CreateDirectory(Path.Combine(dir,"TaskbarStudio","Themes")).FullName;
            var custom = Example.Replace("minimal-dark", "ocean").Replace("Minimal Dark", "Ocean");
            var path = Path.Combine(themes, "theme-ocean.json");
            File.WriteAllText(path, custom, new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(themes,"theme-minimal-dark.json"), custom);
            File.WriteAllText(Path.Combine(themes,"theme-other.json"), custom);
            File.WriteAllText(Path.Combine(themes,"theme-large.json"), new string(' ', 16385));
            Check(catalog.Available().Select(t => t.Id).Order().SequenceEqual(new[] { "minimal-dark","minimal-light","ocean" }), "Catalog");
            Check(catalog.Load("ocean").Name == "Ocean" && catalog.Load("minimal-dark").Name == "Minimal Dark","Resolution");
            Reject(() => catalog.Load("other"));
            Reject(() => catalog.Load("large"));
            File.Delete(path);
            Check(catalog.Resolve(new Profile(1,"default","ocean")) == ThemeCatalog.Default,"Deleted theme");
        });
        Test("Separate profiles round trip, overwrite and invalid saves", dir =>
        {
            var store = new ProfileStore(dir);
            var light = new Profile(1, "default", "minimal-light");
            store.Save(light);
            store.Save(Profile.Default("work"));
            Check(new ProfileStore(dir).Load() == light && store.Load("work") == Profile.Default("work"), "Reopen");
            Reject(() => store.Save(light with {Version=2}));
            Check(store.Load() == light, "Invalid save changed profile");
            store.Save(Profile.Default());
            Check(store.Load() == Profile.Default(), "Overwrite");
        });
        Test("Missing and malformed profiles recover without destructive writes", dir =>
        {
            var store = new ProfileStore(dir);
            Check(store.Load() == Profile.Default(), "Missing");
            var profiles = Directory.CreateDirectory(Path.Combine(dir,"TaskbarStudio","Profiles"));
            var file = Path.Combine(profiles.FullName,"profile-default.json");
            foreach (var bad in new[] { "{", """{"version":1,"id":"default","themeId":"../x"}""",
                """{"version":1,"id":"different","themeId":"ocean"}""",
                """{"version":2,"id":"default","themeId":"ocean"}""", new string(' ',16385) })
            {
                File.WriteAllText(file,bad);
                Check(store.Load() == Profile.Default() && File.ReadAllText(file) == bad, "Damaged file");
            }
            store.Save(Profile.Default());
            Check(File.ReadAllText(file).Contains("minimal-dark"), "Explicit recovery");
        });
        Test("Concurrent profile replacement keeps complete JSON and cleans staging files", dir =>
        {
            var store = new ProfileStore(dir);
            store.Save(new Profile(1,"work","ocean"));
            Parallel.For(0, 24, i =>
            {
                store.Save(new Profile(1,"work",i % 2 == 0 ? "ocean" : "sand"));
                Check(store.Load("work").ThemeId is "ocean" or "sand", "Partial profile");
            });
            Check(Directory.GetFiles(dir,"*.tmp",SearchOption.AllDirectories).Length == 0, "Temporary file left");
        });
        Test("Failed replacement preserves the previous selection", dir =>
        {
            var store = new ProfileStore(dir);
            var original = new Profile(1, "default", "minimal-light");
            store.Save(original);
            var file = Path.Combine(dir, "TaskbarStudio", "Profiles", "profile-default.json");
            File.SetAttributes(file, FileAttributes.ReadOnly);
            try
            {
                try { store.Save(Profile.Default()); throw new Exception("Replaced read-only profile"); }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { }
                Check(store.Load() == original, "Lost saved selection");
                Check(Directory.GetFiles(dir, "*.tmp", SearchOption.AllDirectories).Length == 0, "Temporary file left");
            }
            finally { File.SetAttributes(file, FileAttributes.Normal); }
        });
        Test("Directory junctions cannot redirect themes or profiles", dir =>
        {
            var root = Directory.CreateDirectory(Path.Combine(dir, "TaskbarStudio")).FullName;
            var outside = Directory.CreateDirectory(Path.Combine(dir, "outside")).FullName;
            File.WriteAllText(Path.Combine(outside, "theme-ocean.json"), Example.Replace("minimal-dark", "ocean"));
            foreach (string name in new[] { "Themes", "Profiles", "Icons" })
            {
                var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
                {
                    WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
                    Arguments = $@"/d /c mklink /J {name} ..\outside"
                };
                using var proc = System.Diagnostics.Process.Start(start)!;
                proc.WaitForExit();
                Check(proc.ExitCode == 0, "Could not create fixture");
                try
                {
                    if (name == "Themes")
                    {
                        var catalog = new ThemeCatalog(dir);
                        Reject(() => catalog.Load("ocean"));
                        Check(catalog.Available().Count == 2, "Followed junction in catalog");
                    }
                    else if (name == "Profiles")
                    {
                        var store = new ProfileStore(dir);
                        Reject(() => store.Save(Profile.Default()));
                        Check(!File.Exists(Path.Combine(outside, "profile-default.json")), "External write");
                    }
                    else
                    {
                        var store = new ProfileStore(dir);
                        var draft = store.BeginEdit();
                        draft.SetIcon(DockIcon.Notepad, new byte[IconResources.PixelBytes]);
                        Reject(() => store.Apply(draft));
                        Reject(() => IconResources.ReadImport(Path.Combine(root, name, "example.png")));
                        Check(!Directory.EnumerateFiles(outside, "*.bgra").Any() && !File.Exists(CatalogPath(dir)),
                            "Wrote through junction or committed a missing icon");
                    }
                }
                finally { Directory.Delete(Path.Combine(root, name)); }
            }
        });
        TestProfiles();
        TestIcons();
        TestWindowTracker();
        TestWindowActions();
        Test("FloatingDock mode transitions, retry, session-only startup and close cleanup", DockPositionModeTests.Run);
        Test("Bar placement at 96, 120, 144, 192 and 288 DPI and fixed launcher identities", _ =>
        {
            foreach (int dpi in new[] { 96, 120, 144, 192, 288 })
            {
                int Px(int logical) => logical * dpi / 96;
                var area = new Rectangle(-1920 + Px(48), -240, 1920 - Px(48), 1080 - Px(48));
                var size = new Size(Px(364), Px(66));
                var initial = FloatingDock.DockPlacement.BottomCenter(area, size, Px(10));
                Check(area.Contains(new Rectangle(initial, size)) && initial.Y + size.Height == area.Bottom - Px(10), "Initial placement");
                var edge = FloatingDock.DockPlacement.Constrain(area, size, new Point(-9999, 9999));
                Check(edge == new Point(area.Left, area.Bottom - size.Height), "Drag outside scaled work area");
                Check(FloatingDock.DockPlacement.Constrain(area, size, initial) == initial, "Valid position moved");
            }
            var items = FloatingDock.LauncherItem.BuiltIns.Cast<FloatingDock.LauncherItem>().ToArray();
            Check(items.Select(i => i.Id).SequenceEqual(["notepad", "calculator", "explorer"]), "Launcher IDs");
            Check(items.All(i => Path.IsPathFullyQualified(i.Target) && File.Exists(i.Target)), "Missing launcher targets");
        });
        Test("AppBar registration, transition, negotiation, rejection and removal retry", _ => AppBarSupportTests.Run());
        Console.WriteLine($"{passed} test groups passed.");
    }
}
