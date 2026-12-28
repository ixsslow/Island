using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;
using DynamicIsland.Services;
namespace DynamicIsland;

public class SoundPanel : StackPanel
{
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };

    public SoundPanel()
    {
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DynamicIsland;component/SettingsStyles.xaml", UriKind.Relative) });
        // под курсором не перестраиваем, чтобы не сбить ползунок
        _timer.Tick += async (_, _) => { if (!IsMouseOver) await RenderAsync(); };
        IsVisibleChanged += async (_, _) => { _timer.IsEnabled = IsVisible; if (IsVisible) await RenderAsync(); };
        MouseLeftButtonDown += (_, e) => e.Handled = true;
    }

    static TextBlock Caption(string text) => new() { Text = text, FontSize = 11, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 8, 0, 2) };

    async Task RenderAsync()
    {
        try
        {
            var devices = await DeviceInformation.FindAllAsync(MediaDevice.GetAudioRenderSelector());
            var current = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
            var apps = Audio.Sessions();
            Children.Clear();
            Children.Add(Caption("Куда выводить звук"));
            foreach (var device in devices)
            {
                var button = new Button { Content = new TextBlock { Text = device.Name, TextTrimming = TextTrimming.CharacterEllipsis }, Margin = new Thickness(0, 2, 0, 2) };
                button.SetResourceReference(StyleProperty, "Text");
                if (string.Equals(device.Id, current, StringComparison.OrdinalIgnoreCase))
                    button.Background = new SolidColorBrush(Color.FromArgb(120, 76, 155, 255));
                button.Click += async (_, _) =>
                {
                    try { Audio.SetOutput(device.Id); await RenderAsync(); }
                    catch (Exception ex) { Children.Add(Caption("Не удалось переключить: " + ex.Message)); }
                };
                Children.Add(button);
            }
            Children.Add(Caption("Громкость приложений"));
            foreach (var app in apps)
            {
                var name = new TextBlock { Text = app.Name, Width = 110, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                var slider = new Slider { Minimum = 0, Maximum = 1, Value = app.Level };
                slider.ValueChanged += (_, e) => app.Set((float)e.NewValue);
                Children.Add(new DockPanel { Children = { name, slider } });
            }
        }
        catch (Exception ex) { Children.Clear(); Children.Add(Caption("Звук недоступен: " + ex.Message)); }
    }
}
