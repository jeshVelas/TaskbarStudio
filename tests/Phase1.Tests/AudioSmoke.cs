using System.Diagnostics;
using System.Runtime.InteropServices;
using FloatingDock;
using Personalization;
using static Phase1.Tests.Program;

namespace Phase1.Tests;

internal static partial class DockSmoke
{
    private sealed class TestAudio : IAudioEndpoint
    {
        internal AudioState Current = new("a", "Salida A", 47, false);
        internal Action Notify = () => { };
        internal volatile bool FailRead, FailWrite, Released;
        internal int Writes, Reads, ThreadId;
        internal Action? BeforeRead;
        public AudioState Read()
        {
            Check(Thread.CurrentThread.GetApartmentState() == ApartmentState.MTA, "COM apartment");
            ThreadId = Environment.CurrentManagedThreadId;
            Interlocked.Increment(ref Reads);
            Interlocked.Exchange(ref BeforeRead, null)?.Invoke();
            if (FailRead) throw new COMException("Simulated removal");
            return Volatile.Read(ref Current);
        }
        public void SetVolume(int percent)
        {
            if (FailWrite) throw new COMException("Simulated refusal");
            Current = Current with { Percent = percent };
            Interlocked.Increment(ref Writes);
            Notify();
        }
        public void SetMute(bool muted)
        {
            Current = Current with { Muted = muted };
            Interlocked.Increment(ref Writes);
            Notify();
        }
        public void Dispose()
        {
            Check(ThreadId == Environment.CurrentManagedThreadId, "Released on another apartment");
            Released = true;
        }
    }

    private static void UntilAudio(Func<bool> condition, string description) =>
        Check(SpinWait.SpinUntil(condition, 4000), description);

    internal static void AudioLogic()
    {
        var fake = new TestAudio();
        var resumed = new TestAudio { Current = new("c", "Salida C", 20, true) };
        int connections = 0;
        using var initial = new ManualResetEventSlim();
        fake.BeforeRead = () => Check(initial.Wait(5000), "Initial read barrier");
        using var session = new AudioSession(signal =>
        {
            var endpoint = connections++ == 0 ? fake : resumed;
            endpoint.Notify = signal;
            return endpoint;
        });
        int published = 0;
        session.Changed += () => Interlocked.Increment(ref published);
        initial.Set();
        UntilAudio(() => session.State == fake.Current && Volatile.Read(ref published) == 1, "Initial master state");
        fake.Notify();
        UntilAudio(() => Volatile.Read(ref fake.Reads) >= 2, "Callback not read");
        fake.Current = fake.Current with { Percent = 36 };
        fake.Notify();
        UntilAudio(() => session.State.Percent == 36 && Volatile.Read(ref published) == 2, "Redundant or missing publications");
        Check(fake.Writes == 0, "External update caused a write");
        foreach (int level in new[] { 0, 100, 61 })
        {
            session.Request("a", percent: level);
            UntilAudio(() => session.State.Percent == level, "Slider endpoints");
        }
        foreach (bool muted in new[] { true, false })
        {
            session.Request("a", muted: muted);
            UntilAudio(() => session.State.Muted == muted, "Mute state");
        }
        using var rejection = new ManualResetEventSlim();
        AudioState? rejectedState = null;
        void ObserveRejection()
        {
            var snapshot = session.State;
            if (snapshot.Error == null) return;
            Volatile.Write(ref rejectedState, snapshot);
            rejection.Set();
        }
        // A queued endpoint callback may clear a transient error before polling sees
        // it. Observe the actual publication instead of depending on thread timing.
        session.Changed += ObserveRejection;
        try
        {
            fake.FailWrite = true;
            session.Request("a", percent: 29);
            Check(rejection.Wait(4000) && Volatile.Read(ref rejectedState)?.Percent == 61,
                "Rejected write showed requested value");
        }
        finally { session.Changed -= ObserveRejection; }
        fake.Current = new("b", "Salida B", 9, null, "Sin silencio");
        fake.Notify();
        UntilAudio(() => session.State == fake.Current, "Changed default or partial capabilities");
        fake.Current = AudioState.Unavailable("Sin salida");
        fake.Notify();
        UntilAudio(() => session.State.DeviceId == null, "Disconnect left stale state");
        fake.FailRead = true;
        fake.Notify();
        UntilAudio(() => session.State.Error!.Contains("0x"), "COM error");
        session.Resume();
        UntilAudio(() => session.State == resumed.Current && fake.Released, "Resume did not reconnect");
        session.Dispose();
        Check(session.Completion.Wait(4000) && resumed.Released, "Session cleanup");
        using var absent = new AudioSession(_ => new TestAudio { Current = AudioState.Unavailable("Sin hardware") });
        UntilAudio(() => absent.State.Error == "Sin hardware", "Startup without hardware");
    }

    internal static void AudioQueue()
    {
        var fake = new TestAudio();
        using var session = new AudioSession(signal => { fake.Notify = signal; return fake; });
        UntilAudio(() => session.State.DeviceId == "a", "Initial connection");
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        void PauseRead()
        {
            entered.Reset();
            release.Reset();
            fake.BeforeRead = () => { entered.Set(); Check(release.Wait(5000), "Read barrier timed out"); };
            fake.Notify();
            Check(entered.Wait(4000), "Worker did not reach barrier");
        }
        PauseRead();
        for (int i = 1; i <= 83; i++) session.Request("a", percent: i);
        release.Set();
        UntilAudio(() => session.State.Percent == 83, "Last slider intent lost");
        Check(fake.Writes == 1, "Burst not coalesced");
        PauseRead();
        session.Request("a", percent: 95);
        fake.Current = new("b", "Salida B", 16, false);
        release.Set();
        UntilAudio(() => session.State.DeviceId == "b", "Default did not change");
        Check(fake.Writes == 1 && fake.Current.Percent == 16, "Stale gesture changed another endpoint");
        PauseRead();
        session.Request("b", muted: true);
        session.Dispose();
        release.Set();
        Check(session.Completion.Wait(4000) && fake.Writes == 1 && fake.Released, "Pending write survived close");
        fake.Notify();
    }

    internal static void AudioSurface(string dir)
    {
        var fake = new TestAudio();
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir),
            appBarPlatform: new DockPositionModeTests.FakeAppBarPlatform(),
            connectAudio: signal => { fake.Notify = signal; return fake; });
        dock.Show();
        dock.Activate();
        var button = Descendants(dock).OfType<Button>().Single(b => b.Name == "audio");
        var clock = Descendants(dock).OfType<Button>().Single(b => b.Name == "local-clock");
        foreach (bool vertical in new[] { false, true })
        {
            if (vertical) Edit(dock, true, dialog => { NameProfile(dialog, "&Crear…", "Audio"); SelectTheme(dialog, "minimal-light"); });
            dock.SelectAppBarMode(vertical);
            clock.PerformClick();
            var calendar = dock.OwnedForms.OfType<CalendarPopup>().Single();
            button.Focus();
            Key(button, Keys.Space, dispatch: true);
            var panel = dock.OwnedForms.OfType<AudioPanel>().Single();
            var slider = Descendants(panel).OfType<TrackBar>().Single();
            var mute = Descendants(panel).OfType<Button>().Single();
            WaitForSearch(() => slider.Enabled);
            int[] Artwork()
            {
                var bitmap = (Bitmap)button.Image!;
                return Enumerable.Range(0, bitmap.Width * bitmap.Height)
                    .Select(i => bitmap.GetPixel(i % bitmap.Width, i / bitmap.Width).ToArgb()).ToArray();
            }
            var sounding = Artwork();
            bool volumeFrames = VisualCatalog.Current?.LoadedVolumeFrameCount == 5;
            Check(button.Parent?.Name == "system-zone", "Audio belongs in the system zone");
            Check(calendar.IsDisposed && panel.BackColor == dock.BackColor &&
                Screen.FromControl(button).WorkingArea.Contains(panel.Bounds) && !panel.Bounds.IntersectsWith(dock.Bounds),
                $"Popup layout: vertical={vertical}, calendarClosed={calendar.IsDisposed}, dock={dock.Bounds}, panel={panel.Bounds}");
            Check(slider.AccessibilityObject.Name == "Volumen maestro" && slider.Value == fake.Current.Percent, "Accessible slider state");
            var previous = slider.Value;
            slider.Focus();
            Key(slider, Keys.Right, dispatch: true);
            WaitForSearch(() => fake.Current.Percent == previous + 1);
            Check(Key(slider, Keys.Tab) && mute.Focused, "Tab to mute");
            Key(mute, Keys.Space, dispatch: true);
            WaitForSearch(() => mute.Text == "Activar sonido");
            var silent = Artwork();
            Check(!sounding.SequenceEqual(silent) && button.AccessibleDescription!.Contains("silenciada"), "Mute artwork");
            fake.Current = fake.Current with { Muted = false, Percent = 35 };
            fake.Notify();
            WaitForSearch(() => slider.Value == 35 && mute.Text == "Silenciar");
            fake.Current = fake.Current with { Percent = 82 };
            fake.Notify();
            WaitForSearch(() => slider.Value == 82 && dock.DisplayedAudioState == fake.Current);
            var loud = Artwork();
            Check((!loud.SequenceEqual(sounding)) == volumeFrames &&
                button.AccessibleDescription!.Contains("volumen 82%"),
                "Volume callback must update the accessible state and use the selected catalog's level artwork");
            fake.Current = AudioState.Unavailable("Sin dispositivo");
            fake.Notify();
            WaitForSearch(() => !slider.Enabled && !mute.Enabled);
            var unknown = Artwork();
            Check(!unknown.SequenceEqual(silent) && !unknown.SequenceEqual(sounding), "Missing endpoint showed a known volume state");
            Check(!Descendants(panel).OfType<Label>().Any(l => l.Text == "35 %"), "Disconnect left stale percent");
            fake.Current = new("b", "Salida B", 52, false);
            fake.Notify();
            WaitForSearch(() => slider.Enabled && mute.Enabled && slider.Value == 52);
            WaitForSearch(() => dock.DisplayedAudioState == fake.Current);
            var known = Artwork();
            var session = panel.Session!;
            Check(Key(mute, Keys.Escape) && panel.IsDisposed && button.Focused, "Escape or focus restoration");
            Check(Artwork().SequenceEqual(known) && dock.DisplayedAudioState == fake.Current,
                "Closing the panel lost or staled the dock's shared audio state");
            fake.Current = fake.Current with { Percent = 12 };
            fake.Notify();
            WaitForSearch(() => dock.DisplayedAudioState == fake.Current);
            Check((!Artwork().SequenceEqual(known)) == volumeFrames &&
                button.AccessibleDescription!.Contains("volumen 12%"),
                "Dock stopped tracking audio while the panel was closed or used incorrect catalog artwork");
        }
        button.PerformClick();
        var last = dock.OwnedForms.OfType<AudioPanel>().Single();
        WaitForSearch(() => last.Session?.State.DeviceId != null);
        var running = last.Session!;
        dock.Close();
        Check(last.IsDisposed && running.Completion.Wait(4000), "Dock close left an audio session");
    }

    internal static void ReadAudio()
    {
        using var session = new AudioSession(signal => new CoreAudio(signal));
        UntilAudio(() => session.State.DeviceId != null || session.State.Error != "Consultando la salida de audio…", "Real read timed out");
        var state = session.State;
        Console.WriteLine($"Core Audio read: name={state.DeviceName}, percent={state.Percent}, muted={state.Muted}, status={state.Error}");
        Check(state.DeviceId != null && state.Percent is >= 0 and <= 100 && state.Muted.HasValue, "Live read unavailable");
    }

    internal static void MeasureAudio(string dir)
    {
        using var dock = CreateIsolatedDock(false, new ThemeCatalog(dir), new ProfileStore(dir));
        using var process = Process.GetCurrentProcess();
        Exception? failure = null;
        AudioSession? observedSession = null;
        dock.Shown += async (_, _) =>
        {
            try
            {
                var button = Descendants(dock).OfType<Button>().Single(b => b.Name == "audio");
                AudioPanel Open()
                {
                    button.PerformClick();
                    var panel = dock.OwnedForms.OfType<AudioPanel>().Single();
                    WaitForSearch(() => panel.Session?.State.DeviceId != null);
                    observedSession = panel.Session;
                    return panel;
                }
                void ClosePanel(AudioPanel panel)
                {
                    var session = panel.Session!;
                    panel.Close();
                    Check(!session.Completion.IsCompleted,
                        "Dock audio observation must remain active while the panel is closed");
                }
                async Task Sample(string label)
                {
                    await Task.Delay(500);
                    process.Refresh();
                    var cpu = process.TotalProcessorTime;
                    var elapsed = Stopwatch.StartNew();
                    await Task.Delay(2000);
                    process.Refresh();
                    Console.WriteLine(FormattableString.Invariant(
                        $"{label} ms={elapsed.ElapsedMilliseconds} cpu_ms={(process.TotalProcessorTime-cpu).TotalMilliseconds:F1} private_MiB={process.PrivateMemorySize64/1048576d:F2} ws_MiB={process.WorkingSet64/1048576d:F2} handles={process.HandleCount} threads={process.Threads.Count} gdi={DesktopProbe.GetGuiResources(process.Handle, 0)} user={DesktopProbe.GetGuiResources(process.Handle, 1)}"));
                }
                ClosePanel(Open());
                await Sample("Closed (warm)");
                var open = Open();
                await Sample("Open (idle)");
                ClosePanel(open);
                for (int i = 0; i < 10; i++) ClosePanel(Open());
                await Sample("Closed after 10 cycles");
                for (int i = 0; i < 10; i++) ClosePanel(Open());
                await Sample("Closed after 20 cycles");
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                await Sample("Closed after diagnostic GC");
            }
            catch (Exception ex) { failure = ex; }
            finally { dock.Close(); }
        };
        Application.Run(dock);
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        Check(observedSession?.Completion.Wait(4000) == true,
            "Closing the dock did not stop its shared audio observer");
    }
}
