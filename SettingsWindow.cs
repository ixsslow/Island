using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Controls;
using DynamicIsland.Services;
using Microsoft.Win32;
namespace DynamicIsland;

public class SettingsWindow : Window
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", AppName = "DynamicIsland";
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
    readonly StackPanel _p = new() { Margin = new Thickness(16) };

    public SettingsWindow(Settings s, Action apply)
    {
        Title = "Настройки островка"; Width = 320; SizeToContent = SizeToContent.Height; Topmost = true;
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DynamicIsland;component/SettingsStyles.xaml", UriKind.Relative) });
        Background = new SolidColorBrush(Color.FromRgb(28, 28, 30)); Foreground = Brushes.White;
        // тёмный заголовок окна
        SourceInitialized += (_, _) => { var on = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4); };
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Content = new ScrollViewer { Content = _p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        MaxHeight = SystemParameters.WorkArea.Height - 40;
        Slider("Прозрачность", 0.3, 1, s.Opacity, v => { s.Opacity = v; apply(); });
        Slider("Размер", 0.8, 1.4, s.Scale, v => { s.Scale = v; apply(); });
        Check("Мониторинг", s.Monitoring, v => { s.Monitoring = v; apply(); });
        Check("Музыка", s.Media, v => { s.Media = v; apply(); });
        Check("Задачи и секундомер", s.Tasks, v => { s.Tasks = v; apply(); });
        Check("Прятать в полноэкранном режиме", s.AutoHide, v => { s.AutoHide = v; apply(); });
        Check("Анимации", s.Animations, v => { s.Animations = v; apply(); });
        Check("Светлая тема", s.Light, v => { s.Light = v; apply(); });
        Check("Погода, устройства, окна", s.Extra, v => { s.Extra = v; apply(); });
        Field("Город для погоды", s.City, v => s.City = v);
        Field("Горячая клавиша, например Ctrl+Shift+F9", s.Hotkey, v => { s.Hotkey = v; apply(); });
        Check("Игровой режим (строка вместо скрытия)", s.GameMode, v => { s.GameMode = v; apply(); });
        Check("Предупреждать о перегреве", s.Alerts, v => { s.Alerts = v; apply(); });
        Check("Показывать CPU", s.ShowCpu, v => { s.ShowCpu = v; apply(); });
        Check("Показывать GPU", s.ShowGpu, v => { s.ShowGpu = v; apply(); });
        Check("Показывать RAM", s.ShowRam, v => { s.ShowRam = v; apply(); });
        Check("Показывать сеть", s.ShowNet, v => { s.ShowNet = v; apply(); });
        Check("Показывать диски и батарею", s.ShowDisks, v => { s.ShowDisks = v; apply(); });
        var colors = new WrapPanel { Margin = new Thickness(0, 10, 0, 4) };
        foreach (var hex in new[] { "#4C9BFF", "#B066FF", "#34C759", "#FF9F0A", "#FF5C8A" })
        {
            var dot = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 10, 0),
                Cursor = System.Windows.Input.Cursors.Hand, Background = (Brush)new BrushConverter().ConvertFromString(hex)! };
            dot.MouseLeftButtonDown += (_, _) => { s.Accent = hex; apply(); };
            colors.Children.Add(dot);
        }
        _p.Children.Add(colors);
        Check("Вкладка «Приложения»", s.ShowApps, v => { s.ShowApps = v; apply(); });
        Check("Вкладка «Полка и буфер»", s.ShowShelf, v => { s.ShowShelf = v; apply(); });
        Check("Вкладка «Инструменты»", s.ShowTools, v => { s.ShowTools = v; apply(); });
        Check("Приём звонков", s.Calls, v => { s.Calls = v; apply(); });
        var log = new Button { Content = "Открыть папку с журналом ошибок", Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(8, 4, 8, 4) };
        log.Click += (_, _) =>
        {
            System.IO.Directory.CreateDirectory(App.Folder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(App.Folder) { UseShellExecute = true });
        };
        _p.Children.Add(log);
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        Check("Запускать вместе с Windows", k?.GetValue(AppName) != null, v =>
        {
            using var w = Registry.CurrentUser.CreateSubKey(RunKey);
            if (v) w.SetValue(AppName, $"\"{Environment.ProcessPath}\""); else w.DeleteValue(AppName, false);
        });
        Closed += (_, _) => s.Save();
    }
    void Slider(string label, double min, double max, double value, Action<double> set)
    {
        var caption = new TextBlock { Text = $"{label}: {value * 100:0}%", Margin = new Thickness(0, 6, 0, 0) };
        var slider = new Slider { Minimum = min, Maximum = max, Value = value };
        slider.ValueChanged += (_, e) => { caption.Text = $"{label}: {e.NewValue * 100:0}%"; set(e.NewValue); };
        _p.Children.Add(caption); _p.Children.Add(slider);
    }
    void Field(string label, string value, Action<string> set)
    {
        var t = new TextBox { Text = value };
        t.TextChanged += (_, _) => set(t.Text.Trim());
        _p.Children.Add(new TextBlock { Text = label }); _p.Children.Add(t);
    }
    void Check(string label, bool value, Action<bool> set)
    {
        var c = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 6, 0, 0) };
        c.Click += (_, _) => set(c.IsChecked == true);
        _p.Children.Add(c);
    }
}
