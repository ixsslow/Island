using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace DynamicIsland.Services;

public sealed class SystemMetrics
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus { public uint Length, Load; public ulong Total, Avail, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus s);

    long _idle, _total;
    readonly Dictionary<string, (long Rx, long Tx)> _seen = new();
    (double Down, double Up) _speed;
    DateTime _last, _listed;
    NetworkInterface[]? _adapters;

    public double? Cpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
        long total = kernel + user, dt = total - _total, di = idle - _idle;
        bool first = _total == 0;
        _total = total; _idle = idle;
        return first || dt <= 0 ? null : Math.Clamp(100.0 * (dt - di) / dt, 0, 100);
    }

    public (double UsedGb, double TotalGb)? Ram()
    {
        var s = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref s)) return null;
        const double G = 1 << 30;
        return ((s.Total - s.Avail) / G, s.Total / G);
    }

    // байт/с; берётся самый загруженный адаптер, чтобы VPN и виртуальные сети не удваивали трафик
    public (double Down, double Up) Network()
    {
        var now = DateTime.UtcNow;
        var sec = (now - _last).TotalSeconds;
        if (sec < 0.5) return _speed;
        if (_adapters == null || now - _listed > TimeSpan.FromSeconds(10))
        { _adapters = NetworkInterface.GetAllNetworkInterfaces(); _listed = now; }
        long down = 0, up = 0;
        foreach (var n in _adapters)
        {
            if (n.OperationalStatus != OperationalStatus.Up ||
                n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            IPInterfaceStatistics st;
            try { st = n.GetIPStatistics(); }
            catch (NetworkInformationException) { _adapters = null; continue; }
            if (_seen.TryGetValue(n.Id, out var old))
            {
                down = Math.Max(down, st.BytesReceived - old.Rx);
                up = Math.Max(up, st.BytesSent - old.Tx);
            }
            _seen[n.Id] = (st.BytesReceived, st.BytesSent);
        }
        // лёгкое сглаживание, чтобы цифры не прыгали
        if (_last != default) _speed = ((_speed.Down + down / sec) / 2, (_speed.Up + up / sec) / 2);
        _last = now;
        return _speed;
    }
}
