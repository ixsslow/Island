using System.Runtime.InteropServices;
namespace DynamicIsland.Services;

public static partial class Audio
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnum { void Skip(); void GetDefault(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        void A(); void B(); void C(); void D(); void SetScalar(float level, ref Guid ctx); void F();
        void GetScalar(out float level);
        void G(); void H(); void I(); void J();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
    static IVolume Get(int flow)
    {
        ((IEnum)new Enumerator()).GetDefault(flow, 0, out var d);
        var iid = typeof(IVolume).GUID;
        d.Activate(ref iid, 23, IntPtr.Zero, out var o);
        return (IVolume)o;
    }
    public static (float Level, bool Muted)? State()
    {
        try { var v = Get(0); v.GetScalar(out var l); v.GetMute(out var m); return (l, m); }
        catch (COMException) { return null; }
    }
    public static void ChangeVolume(float delta)
    {
        try { var v = Get(0); v.GetScalar(out var l); var ctx = Guid.Empty; v.SetScalar(Math.Clamp(l + delta, 0f, 1f), ref ctx); }
        catch (COMException) { }
    }
    public static void ToggleMute()
    {
        try { var v = Get(0); v.GetMute(out var m); var ctx = Guid.Empty; v.SetMute(!m, ref ctx); }
        catch (COMException) { }
    }
    public static bool? MicMuted()
    {
        try { Get(1).GetMute(out var m); return m; } catch (COMException) { return null; }
    }
    public static void ToggleMic()
    {
        if (MicMuted() is not { } muted) return;
        var ctx = Guid.Empty;
        Get(1).SetMute(!muted, ref ctx);
    }
}
