using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;
namespace DynamicIsland;

public partial class MainWindow
{
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    readonly Extras _extras = new();
    IntPtr _handle; DateTime _extraAt;

    Button MakeButton(string text, Action click)
    {
        var b = new Button { Content = new TextBlock { Text = text }, Style = (Style)FindResource("Text"), Margin = new Thickness(2) };
        b.Click += (_, _) => { try { click(); } catch (Exception ex) { Info.Text = ex.Message; } };
        return b;
    }
    void BuildQuick()
    {
        foreach (var (icon, name, uri) in new[] { ("\uE701", "Wi-Fi", "network-wifi"), ("\uE702", "Bluetooth", "bluetooth"), ("\uE767", "Звук", "sound"), ("\uE7F4", "Экран", "display"), ("\uEA8F", "Уведомления", "notifications") })
        {
            var button = MakeButton(name, () => Process.Start(new ProcessStartInfo("ms-settings:" + uri) { UseShellExecute = true }));
            var box = new StackPanel();
            box.Children.Add(new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center });
            box.Children.Add(new TextBlock { Text = name, FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center });
            button.Content = box; button.ToolTip = name;
            button.Width = 66; button.Height = 50; button.Padding = new Thickness(0); button.Margin = new Thickness(1);
            Quick.Children.Add(button);
        }
    }
    void ShowMic()
    {
        var muted = Audio.MicMuted();
        Mic.Content = muted switch { true => "Микрофон выключен", false => "Микрофон включён", _ => "Микрофон не найден" };
        Mic.Background = new SolidColorBrush(muted == true ? Color.FromRgb(210, 55, 65) : Color.FromArgb(51, 128, 128, 128));
    }
    void Mic_Click(object s, RoutedEventArgs e)
    {
        try { Audio.ToggleMic(); ShowMic(); } catch (COMException ex) { Info.Text = ex.Message; }
    }
    async Task RefreshExtraAsync()
    {
        if (_expanded && _s.Extra) Cards.ShowVolume();
        if (!_expanded || !_s.Extra || DateTime.Now - _extraAt < TimeSpan.FromSeconds(10)) return;
        _extraAt = DateTime.Now;
        try
        {
            ShowMic();
            var devices = await Extras.DevicesAsync();
            var message = await _extras.WeatherAsync(_s.City);
            var lines = devices.Split('\n').ToList();
            var output = lines.FirstOrDefault(l => l.StartsWith("Вывод: "));
            if (output != null) lines.Remove(output);
            Cards.Set(_extras.Current, message, output?["Вывод: ".Length..]);
            Info.Text = string.Join("\n", lines);
        }
        catch (Exception ex) { Info.Text = "Данные недоступны: " + ex.Message; }
    }
}
