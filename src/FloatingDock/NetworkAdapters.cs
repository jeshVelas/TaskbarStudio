using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace FloatingDock;

internal sealed record AdapterSummary(string Ethernet, WifiAdapter[] PhysicalWifi);

internal interface IAdapterReader : IDisposable
{
    AdapterSummary Read();
}

internal sealed class NetworkAdapters : IAdapterReader
{
    private readonly NetworkAddressChangedEventHandler changed;
    private readonly NetworkAvailabilityChangedEventHandler availability;
    internal NetworkAdapters(Action notify)
    {
        changed = (_, _) => notify();
        availability = (_, _) => notify();
        NetworkChange.NetworkAddressChanged += changed;
        try { NetworkChange.NetworkAvailabilityChanged += availability; }
        catch { NetworkChange.NetworkAddressChanged -= changed; throw; }
    }

    // MIB_IF_ROW2, x64 Windows SDK.
    [StructLayout(LayoutKind.Explicit, Size = 1352)]
    private struct InterfaceRow
    {
        [FieldOffset(8)] internal uint Index;
        [FieldOffset(12)] internal Guid Id;
        [FieldOffset(1128)] internal NetworkInterfaceType Type;
        [FieldOffset(1152)] internal byte Flags;
        [FieldOffset(1160)] internal uint Admin;
        [FieldOffset(1164)] internal uint MediaConnectState;
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint GetIfTable2(out nint table);
    [DllImport("iphlpapi.dll")]
    private static extern void FreeMibTable(nint table);

    private static IEnumerable<InterfaceRow> Rows()
    {
        if (GetIfTable2(out var table) != 0) yield break;
        try
        {
            int count = Marshal.ReadInt32(table);
            for (int i = 0; i < count; ++i)
                yield return Marshal.PtrToStructure<InterfaceRow>(table + 8 + checked(i * Marshal.SizeOf<InterfaceRow>()));
        }
        finally { FreeMibTable(table); }
    }

    private static bool Wired(NetworkInterfaceType type) => type is NetworkInterfaceType.Ethernet
        or NetworkInterfaceType.Ethernet3Megabit or NetworkInterfaceType.FastEthernetFx
        or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.GigabitEthernet;

    internal static WifiLink PhysicalLink(uint admin, uint media) => (admin, media) switch
    {
        (2, _) => WifiLink.RadioOff,
        (1, 1) => WifiLink.Connected,
        (1, 2) => WifiLink.Disconnected,
        _ => WifiLink.Unavailable
    };

    public AdapterSummary Read()
    {
        var rows = Rows().ToArray();
        var interfaces = NetworkInterface.GetAllNetworkInterfaces();
        var wireless = rows.Where(r => r.Type == NetworkInterfaceType.Wireless80211 && (r.Flags & 1) != 0)
            .Select(r => new WifiAdapter(r.Id,
                interfaces.FirstOrDefault(a => Guid.TryParse(a.Id, out var id) && id == r.Id)?.Name ?? $"Wi-Fi (interfaz {r.Index})",
                PhysicalLink(r.Admin, r.MediaConnectState), null, null, null, [],
                Error: "Solo se dispone del estado del enlace físico.")).ToArray();
        var states = new List<string>();
        var seen = new HashSet<Guid>();
        foreach (var adapter in interfaces.Where(a => Wired(a.NetworkInterfaceType)))
        {
            if (!Guid.TryParse(adapter.Id, out var id)) continue;
            var row = rows.FirstOrDefault(r => r.Id == id);
            if (row.Id != Guid.Empty && (row.Flags & 1) == 0) continue;
            seen.Add(id);
            states.Add(row.Admin == 2 ? "deshabilitado" : adapter.OperationalStatus switch
            {
                OperationalStatus.Up => "conectado",
                OperationalStatus.Down or OperationalStatus.LowerLayerDown => "desconectado",
                _ => "estado indeterminado"
            });
        }
        states.AddRange(rows.Where(r => Wired(r.Type) && (r.Flags & 1) != 0 && r.Admin == 2 && !seen.Contains(r.Id))
            .Select(_ => "deshabilitado"));
        return new(states.Count == 0 ? "sin adaptador visible" : string.Join(", ", states.Distinct()), wireless);
    }

    public void Dispose()
    {
        NetworkChange.NetworkAvailabilityChanged -= availability;
        NetworkChange.NetworkAddressChanged -= changed;
    }
}
