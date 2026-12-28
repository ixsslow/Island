using System.Diagnostics;
using System.Runtime.InteropServices;
namespace DynamicIsland.Services;

public record AppVolume(string Name, float Level, Action<float> Set);

public static partial class Audio
{
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager { void A(); void B(); void GetSessions(out ISessions sessions); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions { void GetCount(out int count); void Get(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session); }
    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession { void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); void K(); [PreserveSig] int GetProcessId(out uint pid); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimple { void SetVolume(float level, ref Guid ctx); void GetVolume(out float level); }
    // недокументированный интерфейс Windows для смены устройства по умолчанию
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicy { void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); void SetDefault([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class Policy { }

    public static List<AppVolume> Sessions()
    {
        var result = new List<AppVolume>();
        var iid = typeof(IManager).GUID;
        ((IEnum)new Enumerator()).GetDefault(0, 0, out var device);
        device.Activate(ref iid, 23, IntPtr.Zero, out var manager);
        ((IManager)manager).GetSessions(out var sessions);
        sessions.GetCount(out var count);
        for (var i = 0; i < count; i++)
        {
            sessions.Get(i, out var item);
            ((ISession)item).GetProcessId(out var pid);
            var name = "Системные звуки";
            if (pid != 0)
                try { using var p = Process.GetProcessById((int)pid); name = p.ProcessName; }
                catch (ArgumentException) { continue; }
            var volume = (ISimple)item;
            volume.GetVolume(out var level);
            result.Add(new AppVolume(name, level, v => { var ctx = Guid.Empty; volume.SetVolume(v, ref ctx); }));
        }
        return result.GroupBy(s => s.Name).Select(g => new AppVolume(g.Key, g.First().Level, v => { foreach (var s in g) s.Set(v); })).ToList();
    }
    public static void SetOutput(string deviceId)
    {
        var start = deviceId.IndexOf("MMDEVAPI#", StringComparison.OrdinalIgnoreCase) + "MMDEVAPI#".Length;
        var id = deviceId[start..deviceId.IndexOf("#{", start)];
        var policy = (IPolicy)new Policy();
        for (var role = 0; role < 3; role++) policy.SetDefault(id, role);
    }
}
