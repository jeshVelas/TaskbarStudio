using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FloatingDock;

// Definitions from wlanapi.h. Callback payloads are borrowed until the callback returns.
internal static class WlanApi
{
    private const string Library = "wlanapi.dll";
    internal const uint AcmSource = 8, AcmScanComplete = 7, AcmScanFail = 8, AcmConnectionComplete = 10,
        AcmConnectionAttemptFail = 11;
    internal const int RadioState = 4, CurrentConnection = 7, HasProfile = 2, Infrastructure = 1;
    internal sealed class Client : SafeHandleZeroOrMinusOneIsInvalid
    {
        public Client() : base(true) { }
        protected override bool ReleaseHandle() => WlanCloseHandle(handle, 0) == 0;
    }
    [DllImport(Library)] internal static extern uint WlanOpenHandle(uint version, nint reserved, out uint negotiated, out Client client);
    [DllImport(Library)] private static extern uint WlanCloseHandle(nint client, nint reserved);
    [DllImport(Library)] internal static extern void WlanFreeMemory(nint memory);
    [DllImport(Library)] internal static extern uint WlanEnumInterfaces(Client client, nint reserved, out nint list);
    [DllImport(Library)] internal static extern uint WlanQueryInterface(Client client, in Guid id, int opcode, nint reserved, out int size, out nint data, nint valueType);
    [DllImport(Library)] internal static extern uint WlanGetProfileList(Client client, in Guid id, nint reserved, out nint list);
    [DllImport(Library)] internal static extern uint WlanGetAvailableNetworkList(Client client, in Guid id, uint flags, nint reserved, out nint list);
    [DllImport(Library)] internal static extern uint WlanScan(Client client, in Guid id, nint ssid, nint ie, nint reserved);
    [DllImport(Library)] internal static extern uint WlanConnect(Client client, in Guid id, in ConnectionParameters parameters, nint reserved);
    [DllImport(Library)] internal static extern uint WlanRegisterNotification(Client client, uint source, int ignoreDuplicate,
        NotificationHandler? callback, nint context, nint reserved, out uint previous);
    internal delegate void NotificationHandler(in Notification data, nint context);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Notification { internal uint Source, Code; internal Guid Id; internal int Size; internal nint Data; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct InterfaceInfo
    {
        internal Guid Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Name;
        internal int State;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Profile
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Name;
        internal uint Flags;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Ssid
    {
        internal uint Length;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] internal byte[] Bytes;
        internal readonly string Key => Length <= 32 ? Convert.ToHexString(Bytes.AsSpan(0, (int)Length)) : "";
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Available
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Profile;
        internal Ssid Ssid;
        internal int BssType, BssCount, CanConnect, Reason, PhyCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] internal int[] Phys;
        internal int MorePhys, Signal, Security, Auth, Cipher, Flags, Reserved;
    }
    // Only fields through wlanSignalQuality are needed from WLAN_CONNECTION_ATTRIBUTES.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Current
    {
        internal int State, Mode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Profile;
        internal Ssid Ssid;
        internal int BssType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] internal byte[] Bssid;
        internal int Phy, PhyIndex, Signal;
    }
    // Fixed prefix only. Never marshal the optional profile XML.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ConnectionResult
    {
        internal int Mode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Profile;
        internal Ssid Ssid;
        internal int BssType, Security;
        internal uint Reason;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ConnectionParameters
    {
        internal int Mode;
        [MarshalAs(UnmanagedType.LPWStr)] internal string Profile;
        internal nint Ssid, BssidList;
        internal int BssType, Flags;
    }

    internal static T[] List<T>(uint error, nint buffer) where T : struct
    {
        Check(error);
        try
        {
            var items = new T[Marshal.ReadInt32(buffer)];
            int stride = Marshal.SizeOf<T>();
            for (int i = 0; i < items.Length; i++)
                items[i] = Marshal.PtrToStructure<T>(buffer + 8 + checked(i * stride));
            return items;
        }
        finally { WlanFreeMemory(buffer); }
    }
    internal static void Check(uint code)
    {
        if (code != 0) throw new System.ComponentModel.Win32Exception((int)code);
    }
}
