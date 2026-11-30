using System.Runtime.InteropServices;

namespace FloatingDock;

internal sealed record AudioState(string? DeviceId, string DeviceName, int? Percent, bool? Muted, string? Error = null)
{
    internal static AudioState Unavailable(string message) => new(null, "", null, null, message);
}

internal interface IAudioEndpoint : IDisposable
{
    AudioState Read();
    void SetVolume(int percent);
    void SetMute(bool muted);
}

// One MTA owns the endpoint, its subscriptions and all reads/writes while the panel is open.
internal sealed class AudioSession : IDisposable
{
    private readonly object gate = new();
    private readonly AutoResetEvent work = new(true);
    private readonly Func<Action, IAudioEndpoint> connect;
    private string? target;
    private int? volume;
    private bool? mute;
    private bool reconnect;
    private volatile bool closed;
    private int revision;
    private AudioState state = AudioState.Unavailable("Consultando la salida de audio…");
    internal AudioState State { get { lock (gate) return state; } }
    internal event Action? Changed;
    internal Task Completion => completion.Task;
    private readonly TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal AudioSession(Func<Action, IAudioEndpoint> connect)
    {
        this.connect = connect;
        var thread = new Thread(Run) { IsBackground = true, Name = "Taskbar Studio · Core Audio" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    // The ID comes from the snapshot actually displayed when the user interacted.
    internal void Request(string deviceId, int? percent = null, bool? muted = null)
    {
        lock (gate)
        {
            if (closed || deviceId != state.DeviceId) return;
            target = deviceId;
            if (percent.HasValue) volume = Math.Clamp(percent.Value, 0, 100);
            if (muted.HasValue) mute = muted;
            revision++;
            Signal();
        }
    }

    internal void Resume()
    {
        lock (gate)
        {
            if (closed) return;
            reconnect = true;
            target = null;
            volume = null;
            mute = null;
            revision++;
            state = AudioState.Unavailable("Consultando la salida de audio…");
            Signal();
        }
        Changed?.Invoke();
    }

    private void Signal()
    {
        if (closed) return;
        try { work.Set(); } catch (ObjectDisposedException) { } // Late native callback.
    }

    private void Run()
    {
        IAudioEndpoint? endpoint = null;
        try
        {
            while (true)
            {
                work.WaitOne();
                string? id;
                int? percent;
                bool? muted;
                bool reset;
                int version;
                lock (gate)
                {
                    if (closed) break;
                    (id, percent, muted, reset, version) = (target, volume, mute, reconnect, revision);
                    (target, volume, mute, reconnect) = (null, null, null, false);
                }
                AudioState next;
                try
                {
                    if (reset) { endpoint?.Dispose(); endpoint = null; }
                    endpoint ??= connect(Signal);
                    next = endpoint.Read();
                    if (id != null && next.DeviceId == id && !closed)
                    {
                        try
                        {
                            if (percent is int p && next.Percent.HasValue && p != next.Percent) endpoint.SetVolume(p);
                            if (muted is bool m && next.Muted.HasValue && m != next.Muted && endpoint.Read().DeviceId == id && !closed)
                                endpoint.SetMute(m);
                            next = endpoint.Read(); // Hardware may quantize the requested value.
                        }
                        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
                        {
                            next = endpoint.Read() with { Error = $"Windows rechazó el cambio (0x{ex.HResult:X8})." };
                        }
                    }
                }
                catch (Exception ex) when (ex is COMException or InvalidComObjectException or InvalidCastException or UnauthorizedAccessException)
                {
                    next = AudioState.Unavailable($"Audio no disponible (0x{ex.HResult:X8}). Vuelve a abrir el panel para reintentar.");
                }
                lock (gate)
                {
                    if (closed || version != revision || (next == state && id == null)) continue;
                    state = next;
                }
                Changed?.Invoke();
            }
        }
        finally
        {
            try { endpoint?.Dispose(); }
            finally { work.Dispose(); completion.TrySetResult(); }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (closed) return;
            closed = true;
            Changed = null;
            work.Set();
        }
    }
}
