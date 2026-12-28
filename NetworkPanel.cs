using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace DynamicIsland;

public class NetworkPanel : UniformGrid
{
    const string Wifi = "M4,12 Q16,1 28,12 M8,18 Q16,11 24,18 M12,23 Q16,20 20,23 M16,28 H16.1";
    const string Cable = "M7,5 H25 V20 H20 V25 H12 V20 H7 Z M12,5 V11 M16,5 V11 M20,5 V11 M16,25 V30";
    const string Offline = "M4,16 A12,12 0 1 1 28,16 A12,12 0 1 1 4,16 Z M8,8 L24,24";
    readonly Tile _link = new("подключение"), _down = new("скачивание"), _up = new("отдача");
    DateTime _checked;

    public NetworkPanel()
    {
        Columns = 3; Margin = new Thickness(0, 0, 0, 6);
        _down.Look("M16,3 V21 M9,14 L16,21 L23,14 M6,28 H26", "#1FA463", "#5BD68A");
        _up.Look("M16,22 V4 M9,11 L16,4 L23,11 M6,28 H26", "#F07C28", "#F5B942");
        _link.Look(Offline, "#6B6B75", "#8E8E98");
        foreach (var tile in new[] { _link, _down, _up }) Children.Add(tile);
    }

    public void Update(double down, double up, bool animate)
    {
        if (DateTime.Now - _checked > TimeSpan.FromSeconds(5))
        {
            _checked = DateTime.Now;
            // активными считаются адаптеры со шлюзом
            var active = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                && n.GetIPProperties().GatewayAddresses.Count > 0).ToList();
            var wifi = active.FirstOrDefault(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
            var current = wifi ?? active.FirstOrDefault();
            _link.Value.Text = current == null ? "Нет сети" : wifi != null ? "Wi-Fi" : "Кабель";
            _link.ToolTip = current?.Name;
            if (current == null) _link.Look(Offline, "#6B6B75", "#8E8E98");
            else _link.Look(wifi != null ? Wifi : Cable, "#2574E0", "#45B8E8");
        }
        Show(_down, down, -7, animate);
        Show(_up, up, 7, animate);
    }

    static void Show(Tile tile, double bytes, double jump, bool animate)
    {
        tile.Value.Text = bytes >= 1048576 ? $"{bytes / 1048576:0.0} МБ/с" : $"{bytes / 1024:0} КБ/с";
        // мегабиты: в этих единицах меряют тарифы и диспетчер задач
        tile.Caption.Text = $"{tile.Label}\n{bytes * 8 / 1e6:0.0#} Мбит/с";
        // стрелка подпрыгивает, когда идёт заметный трафик
        if (animate && bytes > 50 * 1024) tile.Jump(jump);
    }

    class Tile : Border
    {
        readonly System.Windows.Shapes.Path _icon = new() { Width = 32, Height = 32, Stroke = Brushes.White, StrokeThickness = 3,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
        readonly Border _badge = new() { Width = 38, Height = 38, CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Center };
        readonly TranslateTransform _move = new();
        public TextBlock Value { get; } = new() { Text = "…", FontSize = 14, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };

        public TextBlock Caption { get; } = new() { FontSize = 10, Opacity = 0.65, TextAlignment = TextAlignment.Center };
        public string Label { get; }
        public Tile(string label)
        {
            Caption.Text = Label = label;
            CornerRadius = new CornerRadius(18); Padding = new Thickness(6, 10, 6, 8); Margin = new Thickness(3);
            Background = new SolidColorBrush(Color.FromArgb(34, 128, 128, 128));
            _icon.RenderTransform = _move;
            _badge.Child = new Viewbox { Margin = new Thickness(8), Child = _icon };
            Child = new StackPanel { Children = { _badge, Value, Caption } };
        }
        public void Look(string icon, string from, string to)
        {
            _icon.Data = Geometry.Parse(icon);
            _badge.Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(from), (Color)ColorConverter.ConvertFromString(to), 45);
        }
        public void Jump(double from) => _move.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(500)) { EasingFunction = new BounceEase { Bounces = 1 } });
    }
}
