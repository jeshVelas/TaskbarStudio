using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FloatingDock;

internal enum BatteryPresence { Unknown, Absent, Present }
internal enum PowerSupply { Unknown, Electrical, Battery }
internal enum BatteryFlow { Unknown, Charging, Discharging, Connected }

internal sealed record BatteryState(BatteryPresence Presence, int? Percent, PowerSupply Supply,
    bool? Charging, bool Low = false, string? Error = null)
{
    internal static BatteryState Unknown { get; } = new(BatteryPresence.Unknown, null, PowerSupply.Unknown, null);
    internal BatteryFlow Flow => Presence != BatteryPresence.Present || Error != null ? BatteryFlow.Unknown :
        Charging == true && Supply != PowerSupply.Battery ? BatteryFlow.Charging :
        Charging == false && Supply == PowerSupply.Electrical ? BatteryFlow.Connected :
        Charging == false && Supply == PowerSupply.Battery ? BatteryFlow.Discharging : BatteryFlow.Unknown;
    internal string Level => Percent is int value ? $"{value} %" : "Porcentaje desconocido";
    internal string Status => Presence == BatteryPresence.Absent ? "Sin batería" : Flow switch
    {
        BatteryFlow.Charging => "Cargando",
        BatteryFlow.Discharging => "Descargando",
        BatteryFlow.Connected => "Conectado; sin cargar",
        _ => "Estado de batería desconocido"
    };
    internal string Source => Supply switch
    {
        PowerSupply.Electrical => "Alimentación eléctrica conectada",
        PowerSupply.Battery => "Alimentación eléctrica desconectada",
        _ => "Fuente de alimentación desconocida"
    };
    internal string Description => string.Join(" · ", new[]
    {
        Presence == BatteryPresence.Unknown ? "Presencia de batería desconocida" : Status,
        Presence == BatteryPresence.Absent ? null : Level, Source, Low ? "Batería baja" : null, Error
    }.Where(value => !string.IsNullOrEmpty(value)));

    internal static BatteryState Decode(byte ac, byte flags, byte percent)
    {
        var supply = ac switch { 0 => PowerSupply.Battery, 1 => PowerSupply.Electrical, _ => PowerSupply.Unknown };
        // 255 is a sentinel, not a combination of all flags (including 8 and 128).
        var presence = flags == 255 || (flags & ~143) != 0 ? BatteryPresence.Unknown : (flags & 128) != 0
            ? BatteryPresence.Absent : BatteryPresence.Present;
        return new(presence, presence != BatteryPresence.Absent && percent <= 100 ? percent : null, supply,
            presence == BatteryPresence.Present ? (flags & 8) != 0 : null,
            presence == BatteryPresence.Present && (flags & 6) != 0);
    }
}

internal interface IPowerPlatform
{
    BatteryState Read();
    IDisposable? Subscribe(nint window, Guid setting);
}

internal sealed class Win32PowerPlatform : IPowerPlatform
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeStatus
    {
        internal byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        internal uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out NativeStatus status);
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern nint RegisterPowerSettingNotification(nint recipient, in Guid setting, uint flags);
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSettingNotification(nint notification);

    public BatteryState Read()
    {
        if (!GetSystemPowerStatus(out var status)) throw new Win32Exception(Marshal.GetLastWin32Error());
        return BatteryState.Decode(status.ACLineStatus, status.BatteryFlag, status.BatteryLifePercent);
    }

    public IDisposable? Subscribe(nint window, Guid setting)
    {
        nint notification = RegisterPowerSettingNotification(window, in setting, 0);
        return notification == 0 ? null : new PowerNotification(notification);
    }

    private sealed class PowerNotification : SafeHandleZeroOrMinusOneIsInvalid
    {
        internal PowerNotification(nint notification) : base(true) => SetHandle(notification);
        protected override bool ReleaseHandle() => UnregisterPowerSettingNotification(handle);
    }
}

// All calls and Changed handlers run on the dock's UI thread. No worker or timer.
internal sealed class PowerMonitor(IPowerPlatform platform, Func<long>? elapsed = null) : IDisposable
{
    internal static readonly Guid PercentageSetting = new("A7AD8041-B45A-4CAE-87A3-EECBB468A9E1");
    internal static readonly Guid SupplySetting = new("5D3E9A59-E9D5-4B00-A6BD-FF34FF516548");
    internal const long ReconcileMilliseconds = 5 * 60 * 1000;
    private readonly List<IDisposable> subscriptions = [];
    private nint window;
    private bool disposed;
    private long lastRead;
    private BatteryPresence lastKnownPresence;
    internal bool Started { get; private set; }
    internal bool Suspended { get; private set; }
    internal BatteryState State { get; private set; } = BatteryState.Unknown;
    internal bool ShowIndicator => State.Presence == BatteryPresence.Present ||
        State.Presence == BatteryPresence.Unknown && lastKnownPresence == BatteryPresence.Present;
    internal event Action? Changed;

    internal void Start(nint handle) { if (disposed) return; Started = true; Attach(handle); }
    internal void Attach(nint handle)
    {
        if (disposed || !Started || handle == 0 || window == handle) return;
        Detach();
        window = handle;
        foreach (var setting in new[] { PercentageSetting, SupplySetting })
        {
            try { if (platform.Subscribe(handle, setting) is { } subscription) subscriptions.Add(subscription); }
            catch (Exception ex) when (ex is Win32Exception or DllNotFoundException or EntryPointNotFoundException) { }
        }
        Refresh();
    }

    internal void Refresh()
    {
        if (disposed || Suspended || window == 0) return;
        lastRead = elapsed?.Invoke() ?? Environment.TickCount64;
        BatteryState next;
        try { next = platform.Read(); }
        catch (Exception ex) when (ex is Win32Exception or DllNotFoundException or EntryPointNotFoundException)
        { next = BatteryState.Unknown with { Error = "Windows no pudo leer la información de energía." }; }
        if (next.Presence != BatteryPresence.Unknown) lastKnownPresence = next.Presence;
        if (next == State) return;
        State = next;
        Changed?.Invoke();
    }

    internal void Reconcile()
    {
        if (disposed || Suspended || window == 0) return;
        if ((elapsed?.Invoke() ?? Environment.TickCount64) - lastRead >= ReconcileMilliseconds) Refresh();
    }

    internal bool Signal(int code, nint data)
    {
        if (disposed || !Started) return false;
        if (code == 4) { Suspended = true; return false; } // PBT_APMSUSPEND
        if (code is 6 or 7 or 18) { Suspended = false; return true; }
        if (Suspended) return false;
        if (code == 10) return true; // PBT_APMPOWERSTATUSCHANGE
        if (code != 0x8013 || data == 0) return false;
        var setting = Marshal.PtrToStructure<Guid>(data);
        // POWERBROADCAST_SETTING: GUID (16), DWORD length (4), DWORD data.
        return (setting == PercentageSetting || setting == SupplySetting) && Marshal.ReadInt32(data, 16) == 4;
    }

    internal void Detach()
    {
        window = 0;
        foreach (var subscription in subscriptions) subscription.Dispose();
        subscriptions.Clear();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Started = false;
        Changed = null;
        Detach();
    }
}
