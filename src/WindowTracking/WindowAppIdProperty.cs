using System.Runtime.InteropServices;

namespace WindowTracking;

internal static class WindowAppIdProperty
{
    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid Format; public uint Id; }

    // PROPVARIANT on Windows x64. The caller clears the returned value.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropertyValue
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Pointer;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(in PropertyKey key, out PropertyValue value);
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetPropertyStoreForWindow(nint window, in Guid iid, out IPropertyStore? store);
    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int PropVariantClear(ref PropertyValue value);

    private static readonly PropertyKey AppId = new() { Format = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };

    // A successful empty property permits the process fallback. A failed read does not.
    public static bool TryRead(nint hwnd, out string? id)
    {
        try { return ReadProperty(hwnd, out id); }
        catch (Exception ex) when (ex is COMException or InvalidComObjectException)
        {
            // A disappearing or inaccessible property store must not discard the window.
            id = null;
            return false;
        }
    }

    private static bool ReadProperty(nint hwnd, out string? id)
    {
        id = null;
        int hr = SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out var store);
        if (store == null) return false;
        try
        {
            if (hr < 0) return false;
            hr = store.GetValue(AppId, out var value);
            try
            {
                if (hr < 0) return false;
                if (value.Type == 0) return true; // VT_EMPTY
                if (value.Type != 31 || value.Pointer == 0) return false; // VT_LPWSTR
                id = Marshal.PtrToStringUni(value.Pointer);
                return !string.IsNullOrEmpty(id);
            }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(store); }
    }
}
