using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Threading.Channels;

namespace FloatingDock;

internal sealed record ConnectionView(AdapterSummary Adapters, WifiView Wifi, string Status, WifiTarget? Pending = null,
    bool Busy = false, bool Loading = false, int PanelVersion = 0)
{
    internal WifiLink DockLink
    {
        get
        {
            if (Loading) return WifiLink.Unavailable;
            var connected = Wifi.Adapters.Where(a => a.Link == WifiLink.Connected);
            if (connected.Any(a => Pending == null || !a.Matches(Pending))) return WifiLink.Connected;
            if (Pending != null) return WifiLink.Changing;
            if (Wifi.Adapters.Any(a => a.Link == WifiLink.Changing)) return WifiLink.Changing;
            if (Wifi.Adapters.Length == 0) return WifiLink.Unavailable;
            if (Wifi.Adapters.Any(a => a.Link == WifiLink.Unavailable)) return WifiLink.Unavailable;
            return Wifi.Adapters.All(a => a.Link == WifiLink.RadioOff) ? WifiLink.RadioOff : WifiLink.Disconnected;
        }
    }
}

internal sealed class ConnectionSession : IDisposable
{
    private abstract record Command;
    private sealed record Update : Command;
    private sealed record Refresh(Guid Adapter, int Version) : Command;
    private sealed record Join(WifiTarget Target, WifiAdapter Previous, int Version) : Command;
    private sealed record Notice(WifiEvent Event, int Generation) : Command;
    private sealed record Expired(int Generation) : Command;

    private readonly Channel<Command> queue = Channel.CreateUnbounded<Command>(new() { SingleReader = true });
    private readonly TimeSpan timeout;
    private readonly Func<Action, IAdapterReader> makeAdapters;
    private readonly Func<Action<WifiEvent>, IWifiService> makeWifi;
    private ConnectionView view = new(new("consultando…", []), new([]), "Consultando adaptadores…", Loading: true);
    private int closed, queuedUpdate, busy, generation;
    // Odd versions belong to an open panel. Changing versions invalidates its commands.
    private int panelVersion, activeVersion;
    private System.Threading.Timer? timer;
    private WifiTarget? pending;
    private WifiTarget? verified;
    private Guid? scanning;
    private bool completedEvent;
    private long lastScan = -10000;
    private string status = "";
    internal ConnectionView View => Volatile.Read(ref view);
    internal event Action? Changed;
    internal Task Completion { get; }

    internal ConnectionSession(Func<Action, IAdapterReader>? adapters = null, Func<Action<WifiEvent>, IWifiService>? wifi = null,
        TimeSpan? timeout = null, bool panelOpen = false)
    {
        makeAdapters = adapters ?? (signal => new NetworkAdapters(signal));
        makeWifi = wifi ?? (signal => new WifiService(signal));
        this.timeout = timeout ?? TimeSpan.FromSeconds(20);
        panelVersion = panelOpen ? 1 : 0;
        Signal();
        Completion = Task.Run(Run);
    }

    private void Signal()
    {
        if (Interlocked.Exchange(ref queuedUpdate, 1) == 0) queue.Writer.TryWrite(new Update());
    }
    private void Notify(WifiEvent e)
    {
        if ((Volatile.Read(ref panelVersion) & 1) == 0 && e.Kind is WifiEventKind.ScanComplete or WifiEventKind.ScanFailed) return;
        if (e.Kind == WifiEventKind.Changed || Volatile.Read(ref busy) == 0) Signal();
        else queue.Writer.TryWrite(new Notice(e, Volatile.Read(ref generation)));
    }
    internal int SetPanelOpen(bool open)
    {
        // Owned by the WinForms thread.
        if (((panelVersion & 1) != 0) != open) Interlocked.Increment(ref panelVersion);
        Signal();
        return panelVersion;
    }
    private bool Submit(Command command) => Volatile.Read(ref closed) == 0 &&
        (panelVersion & 1) != 0 && View.PanelVersion == panelVersion &&
        Interlocked.CompareExchange(ref busy, 1, 0) == 0 && queue.Writer.TryWrite(command);
    internal bool RefreshNetworks(Guid id) => Submit(new Refresh(id, panelVersion));
    internal bool Connect(WifiNetwork network, WifiAdapter shown) =>
        network.CanConnect && shown.Networks.Contains(network) && CanJoin(network.Target, shown) && Submit(new Join(network.Target, shown, panelVersion));

    private static bool CanJoin(WifiTarget target, WifiAdapter adapter) =>
        adapter.Id == target.Adapter && !adapter.Denied && !adapter.Matches(target) &&
        (adapter.Link == WifiLink.Disconnected || (adapter.Link == WifiLink.Connected && adapter.CurrentSsid != null)) &&
        adapter.Networks.Any(n => n.Target == target && n.CanConnect);

    private void Arm(TimeSpan duration)
    {
        int token = Interlocked.Increment(ref generation);
        timer = new System.Threading.Timer(_ => queue.Writer.TryWrite(new Expired(token)), null, duration, Timeout.InfiniteTimeSpan);
    }

    private void Finish(string message)
    {
        verified = null;
        timer?.Dispose();
        timer = null;
        Interlocked.Increment(ref generation);
        completedEvent = false;
        pending = null;
        scanning = null;
        status = message;
        Volatile.Write(ref busy, 0);
    }

    private async Task Run()
    {
        try
        {
            using var wifi = makeWifi(Notify);
            using var adapters = makeAdapters(Signal);
            await foreach (var cmd in queue.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                if (Volatile.Read(ref closed) != 0) break;
                if (cmd is Update) Volatile.Write(ref queuedUpdate, 0);
                int version = Volatile.Read(ref panelVersion);
                if (version != activeVersion)
                {
                    Finish("");
                    activeVersion = version;
                }
                if (cmd is Join j && j.Version != version || cmd is Refresh r && r.Version != version) continue;
                if (cmd is Expired expiry && expiry.Generation != generation) continue;
                AdapterSummary summary;
                try { summary = adapters.Read(); }
                catch (NetworkInformationException) { summary = new("estado no disponible", []); }
                bool details = (version & 1) != 0;
                var current = wifi.Read(cmd is Refresh, details);
                if (Volatile.Read(ref closed) != 0) break;
                if (version != Volatile.Read(ref panelVersion)) continue;
                if (verified != null && !current.Adapters.Any(a => a.Matches(verified)))
                {
                    verified = null;
                    status = "";
                }
                try
                {
                    switch (cmd)
                    {
                        case Join join:
                            var actual = current.Adapters.FirstOrDefault(a => a.Id == join.Target.Adapter);
                            if (actual == null || !CanJoin(join.Target, actual) || actual.Link != join.Previous.Link ||
                                actual.CurrentProfile != join.Previous.CurrentProfile || actual.CurrentSsid != join.Previous.CurrentSsid)
                            {
                                Finish("La conexión o el perfil cambió. Vuelve a seleccionar la red.");
                                break;
                            }
                            pending = join.Target;
                            verified = null;
                            status = "Conectando…";
                            Arm(timeout);
                            Publish(summary, current);
                            if (Volatile.Read(ref closed) == 0 && version == Volatile.Read(ref panelVersion)) wifi.Connect(join.Target);
                            break;
                        case Refresh refresh:
                            var selected = current.Adapters.FirstOrDefault(a => a.Id == refresh.Adapter);
                            if (selected == null || selected.Denied || selected.Link is WifiLink.RadioOff or WifiLink.Unavailable ||
                                current.Error != null || Environment.TickCount64 - lastScan < 5000)
                            {
                                Finish("Estado actualizado.");
                                break;
                            }
                            lastScan = Environment.TickCount64;
                            scanning = selected.Id;
                            verified = null;
                            status = "Buscando redes…";
                            Arm(TimeSpan.FromSeconds(8));
                            if (Volatile.Read(ref closed) == 0 && version == Volatile.Read(ref panelVersion)) wifi.Scan(selected.Id);
                            break;
                        case Notice notice when notice.Generation == generation:
                            var e = notice.Event;
                            if (pending != null && pending.Adapter == e.Adapter && pending.Profile == e.Profile &&
                                (pending.Ssid == e.Ssid || (e.Kind == WifiEventKind.Failed && string.IsNullOrEmpty(e.Ssid))))
                            {
                                if (e.Kind == WifiEventKind.Failed) Finish("Windows indicó que la conexión falló.");
                                else if (e.Kind == WifiEventKind.Completed) completedEvent = true;
                            }
                            else if (scanning == e.Adapter && e.Kind is WifiEventKind.ScanComplete or WifiEventKind.ScanFailed)
                                Finish(e.Kind == WifiEventKind.ScanComplete ? "Lista actualizada." : "Windows no pudo actualizar la lista.");
                            break;
                        case Expired:
                            Finish("Tiempo de espera agotado. Consulta el estado actual del adaptador.");
                            break;
                    }
                    if (pending != null)
                    {
                        var adapter = current.Adapters.FirstOrDefault(a => a.Id == pending.Adapter);
                        if (adapter == null || adapter.Denied || adapter.Link is WifiLink.RadioOff or WifiLink.Unavailable)
                            Finish("El adaptador dejó de estar disponible para confirmar la conexión.");
                        else if (completedEvent && adapter.Matches(pending))
                        {
                            var target = pending;
                            Finish("Conexión verificada.");
                            verified = target;
                        }
                    }
                    if (scanning.HasValue && !current.Adapters.Any(a => a.Id == scanning)) Finish("El adaptador ya no está disponible.");
                }
                catch (Win32Exception ex)
                {
                    Finish(ex.NativeErrorCode == 5 ? "Windows denegó la operación. Revisa permisos y directivas." :
                        $"Windows rechazó la operación ({ex.NativeErrorCode}).");
                    current = wifi.Read(details: details);
                }
                Publish(summary, current);
            }
        }
        catch (Exception ex) when (ex is NetworkInformationException or Win32Exception or DllNotFoundException or UnauthorizedAccessException)
        {
            Finish("El servicio de conectividad no está disponible. Vuelve a abrir el panel.");
            Publish(new("estado no disponible", []), new([], "Estado Wi-Fi desconocido."));
        }
        finally { timer?.Dispose(); }
    }

    private void Publish(AdapterSummary adapters, WifiView wifi)
    {
        if (Volatile.Read(ref closed) != 0) return;
        Volatile.Write(ref view, new(adapters, wifi.WithPhysicalLinks(adapters.PhysicalWifi), status, pending,
            Volatile.Read(ref busy) != 0, PanelVersion: activeVersion));
        Changed?.Invoke();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref closed, 1) != 0) return;
        queue.Writer.TryComplete();
    }
}
