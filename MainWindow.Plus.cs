using System.Media;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
namespace DynamicIsland;

public partial class MainWindow
{
    bool _game; DateTime _heatAt;
    Color AccentColor => (Color)ColorConverter.ConvertFromString(_s.Accent);

    // свёрнутым датчики читаются редко и только ради предупреждений или игрового режима
    bool NeedSensors() => _s.Monitoring && (_expanded
        ? _data == null || DateTime.Now.Second % 2 == 0
        : (_s.Alerts || _game) && DateTime.Now.Second % (_game ? 2 : 10) == 0);

    void CheckHeat()
    {
        if (!_s.Alerts || _expanded || DateTime.Now - _heatAt < TimeSpan.FromMinutes(5)) return;
        var text = _data?.GpuTemp >= 83 ? $"Видеокарта горячая: {_data.GpuTemp:0}°C"
            : _data?.CpuTemp >= 90 ? $"Процессор горячий: {_data.CpuTemp:0}°C"
            : _hw?.DiskTemp >= 65 ? $"Диск горячий: {_hw.DiskTemp:0}°C" : null;
        if (text == null) return;
        _heatAt = DateTime.Now;
        SystemSounds.Exclamation.Play();
        Banner("\uE7BA", text);
    }

    void ApplyStyle()
    {
        Play.Background = Progress.Foreground = new SolidColorBrush(AccentColor);
        _retint = true;
        Tint();
    }

    void ApplyMetrics()
    {
        static Visibility V(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
        CpuTile.Visibility = V(_s.ShowCpu); GpuTile.Visibility = V(_s.ShowGpu); RamTile.Visibility = V(_s.ShowRam);
        Tiles.Columns = Math.Max(1, new[] { _s.ShowCpu, _s.ShowGpu, _s.ShowRam }.Count(x => x));
        if (!_s.ShowNet) Net.Visibility = Visibility.Collapsed;
        if (!_s.ShowDisks) Stats.Visibility = Visibility.Collapsed;
    }

    void RegisterKey()
    {
        if (_handle == IntPtr.Zero) return;
        UnregisterHotKey(_handle, 1);
        var text = _s.Hotkey.Trim();
        if (text.Length == 1) text = "Ctrl+Alt+" + text;
        uint mod = 0; var key = Key.None;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries))
            switch (part.ToLowerInvariant())
            {
                case "alt": mod |= 1; break;
                case "ctrl": mod |= 2; break;
                case "shift": mod |= 4; break;
                case "win": mod |= 8; break;
                default:
                    var name = part.Length == 1 && char.IsAsciiDigit(part[0]) ? "D" + part : part;
                    if (!int.TryParse(name, out _) && Enum.TryParse(name, true, out Key parsed)) key = parsed;
                    break;
            }
        // одиночную букву глобально не перехватываем
        var valid = key != Key.None && (mod != 0 || (key >= Key.F1 && key <= Key.F24));
        Island.ToolTip = valid && RegisterHotKey(_handle, 1, mod, (uint)KeyInterop.VirtualKeyFromKey(key)) ? null : $"Клавиши {text} недоступны";
    }
}
