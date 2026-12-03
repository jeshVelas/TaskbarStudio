using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using static FloatingDock.WlanApi;

namespace FloatingDock;

internal enum WifiLink { Unavailable, RadioOff, Disconnected, Connected, Changing }
internal sealed record WifiTarget(Guid Adapter, string Ssid, int BssType, int Auth, int Cipher, string Profile);
internal sealed record WifiNetwork(WifiTarget Target, int Signal, bool CanConnect)
{
    internal static string DisplayName(string key)
    {
        if (key.Length == 0) return "Red oculta";
        try
        {
            var name = new UTF8Encoding(false, true).GetString(Convert.FromHexString(key));
            if (!string.IsNullOrWhiteSpace(name) && !name.EnumerateRunes().Any(r => Rune.GetUnicodeCategory(r) is
                UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
                return name;
        }
        catch (DecoderFallbackException) { }
        return $"SSID [{key}]";
    }
    public override string ToString() => $"{DisplayName(Target.Ssid)} · {Signal} % · " +
        (Target.Profile.Length == 0 ? "sin perfil" : CanConnect ? "perfil guardado" : "no disponible");
}
internal sealed record WifiAdapter(Guid Id, string Name, WifiLink Link, string? CurrentSsid, string? CurrentProfile,
    int? Signal, WifiNetwork[] Networks, bool Denied = false, string? Error = null)
{
    public override string ToString() => Name;
    internal bool Matches(WifiTarget t) => Id == t.Adapter && Link == WifiLink.Connected &&
        CurrentSsid == t.Ssid && CurrentProfile == t.Profile;
}
internal sealed record WifiView(WifiAdapter[] Adapters, string? Error = null)
{
    internal WifiAdapter? Preferred => Adapters.FirstOrDefault(a => a.Link == WifiLink.Connected) ?? Adapters.FirstOrDefault();

    // Presentation only. Operations must revalidate against Native Wi-Fi.
    internal WifiView WithPhysicalLinks(WifiAdapter[] physical)
    {
        if (physical.Length == 0) return this;
        var result = Adapters.ToList();
        foreach (var adapter in physical)
        {
            int index = result.FindIndex(a => a.Id == adapter.Id);
            if (index < 0) result.Add(adapter);
            else if (result[index].Link == WifiLink.Unavailable && adapter.Link != WifiLink.Unavailable)
                result[index] = result[index] with { Link = adapter.Link, Error = result[index].Error ?? adapter.Error };
        }
        return this with { Adapters = result.ToArray() };
    }
}
internal enum WifiEventKind { Changed, Completed, Failed, ScanComplete, ScanFailed }
internal sealed record WifiEvent(WifiEventKind Kind, Guid Adapter = default, string? Profile = null, string? Ssid = null);
internal interface IWifiService : IDisposable
{
    WifiView Read(bool retryAccess = false, bool details = true);
    void Connect(WifiTarget target);
    void Scan(Guid adapter);
}

internal sealed class WifiService : IWifiService
{
    private Client? client;
    private readonly NotificationHandler callback;
    private readonly Action<WifiEvent> notify;
    private bool registered, locationDenied;
    private volatile bool readingDetails;
    private readonly bool basicOnly;
    internal WifiService(Action<WifiEvent> notify, bool basicOnly = false)
    {
        this.notify = notify;
        this.basicOnly = basicOnly;
        callback = OnNotification;
    }

    private void Open()
    {
        if (client != null) return;
        Check(WlanOpenHandle(2, 0, out _, out var opened));
        client = opened;
        registered = WlanRegisterNotification(opened, AcmSource, 0, callback, 0, 0, out _) == 0;
    }

    private void OnNotification(in Notification data, nint context)
    {
        if (data.Source != AcmSource) return;
        if (!readingDetails)
        {
            // Only link, interface, radio/power and autoconfiguration changes affect the dock.
            // Ignore scan/profile traffic, and never copy a network name in basic mode.
            if (data.Code is 1 or 2 or 6 or 9 or AcmConnectionComplete or AcmConnectionAttemptFail or 13 or 14 or 20 or 21 or 24 or 27)
                notify(new(WifiEventKind.Changed, data.Id));
            return;
        }
        if (data.Code is AcmConnectionComplete or AcmConnectionAttemptFail && data.Data != 0 && data.Size >= Marshal.SizeOf<ConnectionResult>())
        {
            var result = Marshal.PtrToStructure<ConnectionResult>(data.Data);
            notify(new(data.Code == AcmConnectionComplete && result.Reason == 0 ? WifiEventKind.Completed : WifiEventKind.Failed,
                data.Id, result.Profile, result.Ssid.Key));
        }
        else notify(new(data.Code switch { AcmScanComplete => WifiEventKind.ScanComplete, AcmScanFail => WifiEventKind.ScanFailed,
            _ => WifiEventKind.Changed }, data.Id));
    }

    public WifiView Read(bool retryAccess = false, bool details = true)
    {
        readingDetails = details && !basicOnly;
        if (retryAccess) locationDenied = false;
        try
        {
            Open();
            var list = List<InterfaceInfo>(WlanEnumInterfaces(client!, 0, out var pointer), pointer);
            var adapters = list.Select(info => ReadAdapter(info, details && !basicOnly)).ToArray();
            if (locationDenied)
                adapters = adapters.Select(a => a with { Denied = true, CurrentSsid = null, CurrentProfile = null,
                    Signal = null, Networks = [] }).ToArray();
            return new(adapters, registered ? null : "Sin notificaciones WLAN. Solo consulta y actualización manual.");
        }
        catch (Win32Exception e)
        {
            Dispose();
            client = null;
            registered = false;
            return new([], e.NativeErrorCode switch
            {
                1062 => "El servicio Wi-Fi de Windows está detenido.",
                5 => "Windows denegó el acceso al servicio Wi-Fi.",
                _ => $"Wi-Fi no disponible (Windows {e.NativeErrorCode})."
            });
        }
    }

    private bool RadioOff(Guid id)
    {
        if (WlanQueryInterface(client!, id, RadioState, 0, out int size, out var data, 0) != 0) return false;
        try
        {
            int count = Marshal.ReadInt32(data);
            if (count < 1 || count > (size - 4) / 12) return false;
            for (int i = 0; i < count; ++i)
                if (Marshal.ReadInt32(data, 8 + i * 12) != 2 && Marshal.ReadInt32(data, 12 + i * 12) != 2) return false;
            return true;
        }
        finally { WlanFreeMemory(data); }
    }

    internal static WifiLink Interpret(int state) => state switch
    {
        1 or 2 => WifiLink.Connected, 4 => WifiLink.Disconnected,
        3 or 5 or 6 or 7 => WifiLink.Changing, _ => WifiLink.Unavailable
    };

    private WifiAdapter ReadAdapter(InterfaceInfo info, bool details)
    {
        var link = Interpret(info.State);
        string? ssid = null, profile = null, error = null;
        int? signal = null;
        WifiNetwork[] networks = [];
        try
        {
            if (link != WifiLink.Connected && RadioOff(info.Id)) link = WifiLink.RadioOff;
            if (details && !locationDenied && link == WifiLink.Connected)
            {
                Check(WlanQueryInterface(client!, info.Id, CurrentConnection, 0, out int size, out var pointer, 0));
                try
                {
                    if (size >= Marshal.SizeOf<Current>())
                    {
                        var current = Marshal.PtrToStructure<Current>(pointer);
                        if (current.State is 1 or 2)
                            (ssid, profile, signal) = (current.Ssid.Key, current.Profile, Math.Clamp(current.Signal, 0, 100));
                        else link = WifiLink.Changing;
                    }
                }
                finally { WlanFreeMemory(pointer); }
            }
            if (details && !locationDenied && link is not (WifiLink.RadioOff or WifiLink.Unavailable))
            {
                var available = List<Available>(WlanGetAvailableNetworkList(client!, info.Id, 0, 0, out var ptr), ptr);
                var rc = WlanGetProfileList(client!, info.Id, 0, out ptr);
                var profiles = rc == 0 ? List<Profile>(rc, ptr).Select(p => p.Name).ToHashSet(StringComparer.Ordinal) : [];
                if (rc != 0) error = $"Windows no permite consultar los perfiles ({rc}).";
                networks = Networks(info.Id, available, profiles, registered, profile);
            }
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 5) { locationDenied = true; }
        catch (Win32Exception e) { error = $"No se pudo actualizar Wi-Fi (Windows {e.NativeErrorCode})."; }
        return new(info.Id, info.Name, link, ssid, profile, signal, networks, locationDenied, error);
    }

    internal static WifiNetwork[] Networks(Guid id, Available[] available, HashSet<string> profiles, bool subscribed,
        string? activeProfile = null) =>
        available.Select(n =>
        {
            string profile = (n.Flags & HasProfile) != 0 && profiles.Contains(n.Profile) ? n.Profile : "";
            var target = new WifiTarget(id, n.Ssid.Key, n.BssType, n.Auth, n.Cipher, profile);
            return new WifiNetwork(target, Math.Clamp(n.Signal, 0, 100), subscribed && n.CanConnect != 0 &&
                profile.Length > 0 && target.Ssid.Length > 0 && n.BssType == Infrastructure);
        }).GroupBy(n => (n.Target.Ssid, n.Target.BssType, n.Target.Auth, n.Target.Cipher))
        .Select(g => g.OrderByDescending(n => n.Target.Profile == activeProfile).ThenByDescending(n => n.CanConnect)
            .ThenByDescending(n => n.Target.Profile.Length > 0)
            .ThenByDescending(n => n.Signal).ThenBy(n => n.Target.Profile, StringComparer.Ordinal).First())
        .OrderByDescending(n => n.Signal).ThenBy(n => n.Target.Ssid, StringComparer.Ordinal).ToArray();

    public void Scan(Guid adapter)
    {
        var rc = WlanScan(client!, adapter, 0, 0, 0);
        if (rc == 5) locationDenied = true;
        Check(rc);
    }

    public void Connect(WifiTarget target)
    {
        // Pin the exact selected SSID even if a saved profile has several SSIDs.
        var bytes = Convert.FromHexString(target.Ssid);
        var ssid = Marshal.AllocHGlobal(Marshal.SizeOf<Ssid>());
        try
        {
            var padded = new byte[32];
            bytes.CopyTo(padded, 0);
            Marshal.StructureToPtr(new Ssid { Length = (uint)bytes.Length, Bytes = padded }, ssid, false);
            var parameters = new ConnectionParameters { Mode = 0, Profile = target.Profile, Ssid = ssid, BssType = target.BssType };
            Check(WlanConnect(client!, target.Adapter, parameters, 0));
        }
        finally { Marshal.FreeHGlobal(ssid); }
    }

    public void Dispose()
    {
        if (client != null && registered) WlanRegisterNotification(client, 0, 0, null, 0, 0, out _);
        client?.Dispose();
        GC.KeepAlive(callback);
    }
}
