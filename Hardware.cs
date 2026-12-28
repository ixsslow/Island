using LibreHardwareMonitor.Hardware;
using System.Runtime.InteropServices;
namespace DynamicIsland.Services;

public record HwData(float? CpuTemp, float? GpuLoad, float? GpuTemp, float? VramMb, float? VramTotalMb, string Disks);

public sealed class Hardware : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Power { public byte Ac, Flag, Percent, Saver; public int Life, FullLife; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power p);
    readonly Computer _pc = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsStorageEnabled = true };
    public Hardware() => _pc.Open();
    public float DiskTemp { get; private set; }
    string _disks = ""; DateTime _disksAt;

    public static string Battery() =>
        GetSystemPowerStatus(out var p) && (p.Flag & 128) == 0 && p.Percent <= 100
            ? $"Батарея {p.Percent}%{(p.Ac == 1 ? " (сеть)" : "")}" : "";

    public HwData Read()
    {
        float? cpu = null, load = null, temp = null, used = null, total = null;
        var disks = new List<string>();
        var disksDue = DateTime.Now - _disksAt > TimeSpan.FromSeconds(30);
        if (disksDue) DiskTemp = 0;
        // сначала дискретные видеокарты
        foreach (var h in _pc.Hardware.OrderBy(x => x.HardwareType switch { HardwareType.GpuNvidia => 0, HardwareType.GpuAmd => 1, _ => 2 }))
        {
            if (h.HardwareType == HardwareType.Storage && !disksDue) continue;
            h.Update();
            float? V(SensorType t, params string[] names) => names
                .Select(n => h.Sensors.FirstOrDefault(s => s.SensorType == t && s.Name.Contains(n) && s.Value != null)?.Value)
                .FirstOrDefault(v => v != null);
            static string F(float? v, string u) => v is null ? "н/д" : $"{v:0}{u}";
            if (h.HardwareType == HardwareType.Cpu)
                cpu = V(SensorType.Temperature, "Package", "Tctl", "Core");
            else if (h.HardwareType == HardwareType.Storage)
                { DiskTemp = Math.Max(DiskTemp, V(SensorType.Temperature, "Temperature") ?? 0); disks.Add($"Диск {h.Name}: {F(V(SensorType.Temperature, "Temperature"), "°C")}, {F(V(SensorType.Load, "Total Activity"), "%")}"); }
            else if (load == null)
            {
                load = V(SensorType.Load, "GPU Core", "D3D 3D");
                temp = V(SensorType.Temperature, "GPU Core");
                used = V(SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used");
                total = V(SensorType.SmallData, "GPU Memory Total");
            }
        }
        if (disksDue) { _disks = string.Join("\n", disks); _disksAt = DateTime.Now; }
        return new HwData(cpu, load, temp, used, total, _disks);
    }
    public void Dispose() => _pc.Close();
}
