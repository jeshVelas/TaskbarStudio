using System.Runtime.InteropServices;

namespace FloatingDock;

// Core Audio desktop ABI. Only the vtable prefix through the last method used is needed.
internal static class AudioInterop
{
    internal const int Render = 0, Multimedia = 1;
    internal static readonly Guid EnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    internal static readonly PropertyKey FriendlyName = new() { Format = new("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyKey { public Guid Format; public uint Id; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct PropertyValue
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Pointer;
    }
    [DllImport("ole32.dll", ExactSpelling = true)]
    internal static extern int PropVariantClear(ref PropertyValue value);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, uint mask, out nint collection);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient callback);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient callback);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig] int Activate(in Guid iid, uint context, nint parameters, out IAudioEndpointVolume volume);
        [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(in PropertyKey key, out PropertyValue value);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int GetChannelCount(out uint channels);
        [PreserveSig] int SetMasterVolumeLevel(float level, nint context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float scalar, nint context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float scalar);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, nint context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float scalar, nint context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float scalar);
        [PreserveSig] int SetMute(int muted, nint context);
        [PreserveSig] int GetMute(out int muted);
    }

    [ComVisible(true), Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolumeCallback { [PreserveSig] int OnNotify(nint data); }

    [ComVisible(true), Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged(nint id, uint state);
        [PreserveSig] int OnDeviceAdded(nint id);
        [PreserveSig] int OnDeviceRemoved(nint id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, nint id);
        [PreserveSig] int OnPropertyValueChanged(nint id, PropertyKey key);
    }
}

internal sealed class CoreAudio : IAudioEndpoint
{
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class Events(Action signal) : AudioInterop.IAudioEndpointVolumeCallback, AudioInterop.IMMNotificationClient
    {
        internal int NameChanged;
        public int OnNotify(nint data) { signal(); return 0; }
        public int OnDeviceStateChanged(nint id, uint state) { signal(); return 0; }
        public int OnDeviceAdded(nint id) { signal(); return 0; }
        public int OnDeviceRemoved(nint id) { signal(); return 0; }
        public int OnDefaultDeviceChanged(int flow, int role, nint id)
        {
            if (flow == AudioInterop.Render && role == AudioInterop.Multimedia) signal();
            return 0;
        }
        public int OnPropertyValueChanged(nint id, AudioInterop.PropertyKey key)
        {
            if (key.Id == AudioInterop.FriendlyName.Id && key.Format == AudioInterop.FriendlyName.Format)
            {
                Interlocked.Exchange(ref NameChanged, 1);
                signal();
            }
            return 0;
        }
    }

    private readonly AudioInterop.IMMDeviceEnumerator devices;
    private readonly Events events;
    private AudioInterop.IAudioEndpointVolume? volume;
    private string? boundId;
    private string name = "";

    internal CoreAudio(Action signal)
    {
        events = new(signal);
        devices = (AudioInterop.IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(AudioInterop.EnumeratorClass, true)!)!;
        try { Check(devices.RegisterEndpointNotificationCallback(events)); }
        catch { Marshal.ReleaseComObject(devices); throw; }
    }

    public AudioState Read()
    {
        int hr = devices.GetDefaultAudioEndpoint(AudioInterop.Render, AudioInterop.Multimedia, out var device);
        if (hr == unchecked((int)0x80070490))
        {
            Unbind();
            return AudioState.Unavailable("No hay dispositivo de salida predeterminado.");
        }
        Check(hr);
        try
        {
            Check(device.GetId(out var id));
            if (id != boundId)
            {
                Unbind();
                Check(device.Activate(typeof(AudioInterop.IAudioEndpointVolume).GUID, 23, 0, out var next));
                try { Check(next.RegisterControlChangeNotify(events)); }
                catch { Marshal.ReleaseComObject(next); throw; }
                volume = next;
                boundId = id;
                name = Name(device);
            }
            if (Interlocked.Exchange(ref events.NameChanged, 0) != 0) name = Name(device);
            bool levelAvailable = Supported(volume!.GetMasterVolumeLevelScalar(out float scalar));
            bool muteAvailable = Supported(volume.GetMute(out int muted));
            return new(id, name, levelAvailable ? Math.Clamp((int)MathF.Round(scalar * 100), 0, 100) : null,
                muteAvailable ? muted != 0 : null, !levelAvailable ? "Volumen no disponible en esta salida." :
                !muteAvailable ? "Silencio no disponible en esta salida." : null);
        }
        catch (COMException) { Unbind(); throw; }
        finally { Marshal.ReleaseComObject(device); }
    }

    private static string Name(AudioInterop.IMMDevice device)
    {
        const string fallback = "Salida predeterminada";
        if (device.OpenPropertyStore(0, out var store) < 0) return fallback;
        try
        {
            int hr = store.GetValue(AudioInterop.FriendlyName, out var value);
            try { return hr >= 0 && value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) ?? fallback : fallback; }
            finally { AudioInterop.PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    public void SetVolume(int percent) => Check(volume!.SetMasterVolumeLevelScalar(percent / 100f, 0));
    public void SetMute(bool muted) => Check(volume!.SetMute(muted ? 1 : 0, 0));
    private static bool Supported(int hr)
    {
        if (hr is unchecked((int)0x80004001) or unchecked((int)0x80070032)) return false;
        Check(hr);
        return true;
    }
    private static void Check(int hr) { if (hr < 0) throw new COMException("Core Audio", hr); }

    private void Unbind()
    {
        if (volume == null) return;
        volume.UnregisterControlChangeNotify(events);
        Marshal.ReleaseComObject(volume);
        volume = null;
        boundId = null;
    }

    public void Dispose()
    {
        Unbind();
        devices.UnregisterEndpointNotificationCallback(events);
        Marshal.ReleaseComObject(devices);
    }
}
