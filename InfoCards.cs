using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;
namespace DynamicIsland;

public class InfoCards : StackPanel
{
    readonly Canvas _sky = Art(), _speaker = Art(), _device = Art();
    readonly TextBlock _temp = Text(22), _place = Text(10), _level = Text(17), _volumeHint = Text(10), _outTitle = Text(11), _outName = Text(10);
    readonly Border _weather, _volume, _output, _volumeBadge;
    string _skyKey = "-", _volumeKey = "-";

    public InfoCards()
    {
        Margin = new Thickness(0, 0, 0, 4);
        _temp.FontWeight = _level.FontWeight = _outTitle.FontWeight = FontWeights.Bold;
        _place.TextWrapping = TextWrapping.Wrap;
        _outName.TextTrimming = TextTrimming.CharacterEllipsis;
        _weather = Card(new Viewbox { Width = 48, Height = 48, Child = _sky }, _temp, _place);
        _volumeBadge = Badge(_speaker, "#9B51E0", "#4A2FD0");
        _volume = Card(_volumeBadge, _level, _volumeHint);
        _output = Card(Badge(_device, "#11998E", "#2FCB72"), _outTitle, _outName);
        _outTitle.Text = "Вывод";
        var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Children = { _volume, _output } };
        Children.Add(_weather); Children.Add(row);

        _volume.ToolTip = "Клик: выключить звук. Колёсико: громкость";
        _volume.MouseLeftButtonDown += (_, e) => { e.Handled = true; Audio.ToggleMute(); ShowVolume(); };
        _volume.MouseWheel += (_, e) => { e.Handled = true; Audio.ChangeVolume(e.Delta > 0 ? 0.05f : -0.05f); ShowVolume(); };
        _output.MouseLeftButtonDown += (_, e) => { e.Handled = true; Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true }); };
        _volume.Cursor = _output.Cursor = System.Windows.Input.Cursors.Hand;
    }

    static TextBlock Text(double size) => new() { FontSize = size };
    static Canvas Art() => new() { Width = 32, Height = 32 };
    static Color Hex(string s) => (Color)ColorConverter.ConvertFromString(s);
    static Brush Gradient(string a, string b) => new LinearGradientBrush(Hex(a), Hex(b), 45);
    static Border Badge(Canvas art, string a, string b) => new() { Width = 38, Height = 38, CornerRadius = new CornerRadius(12),
        Background = Gradient(a, b), Child = new Viewbox { Margin = new Thickness(7), Child = art } };

    static Border Card(FrameworkElement icon, TextBlock title, TextBlock sub)
    {
        var text = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { title, sub } };
        var dock = new DockPanel { Children = { icon, text } };
        var card = new Border { Child = dock, CornerRadius = new CornerRadius(18), Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(3), Background = new SolidColorBrush(Color.FromArgb(34, 128, 128, 128)) };
        // значок слегка увеличивается под курсором
        var scale = new ScaleTransform();
        icon.RenderTransform = scale; icon.RenderTransformOrigin = new Point(0.5, 0.5);
        void To(double k)
        {
            var a = new DoubleAnimation(k, TimeSpan.FromMilliseconds(200));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, a); scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        card.MouseEnter += (_, _) => To(1.18);
        card.MouseLeave += (_, _) => To(1);
        return card;
    }

    static void Draw(Canvas canvas, string data, string color, bool line = false)
    {
        var brush = new SolidColorBrush(Hex(color));
        canvas.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(data), Fill = line ? null : brush, Stroke = line ? brush : null,
            StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
    }

    public void Set(Weather? w, string message, string? device)
    {
        var name = device?.Split(" (")[0] ?? "не найден";
        _outName.Text = name; _output.ToolTip = device;
        var key = w is null ? "" : $"{w.Code}{w.Day}";
        if (w is null) { _temp.Text = "—"; _place.Text = message; }
        else
        {
            var about = w.Code switch { 0 => "Ясно", 1 or 2 => "Облачно с прояснениями", 3 => "Пасмурно", 45 or 48 => "Туман",
                >= 95 => "Гроза", 85 or 86 or (>= 71 and <= 77) => "Снег", >= 51 => "Дождь", _ => "Погода" };
            _temp.Text = $"{w.Temp:0}°";
            _place.Text = $"{w.City}: {about}, ветер {w.Wind:0} м/с";
            _weather.ToolTip = "Данные: Open-Meteo";
        }
        if (key != _skyKey) { _skyKey = key; DrawSky(w); }

        var headphones = new[] { "head", "науш", "buds", "airpods", "arctis", "sonar" }.Any(x => name.Contains(x, StringComparison.OrdinalIgnoreCase));
        _device.Children.Clear();
        if (headphones)
        {
            Draw(_device, "M6,20 V16 A10,10 0 0 1 26,16 V20", "#FFFFFF", true);
            Draw(_device, "M4,18 H11 V28 H4 Z M21,18 H28 V28 H21 Z", "#FFFFFF");
        }
        else
        {
            Draw(_device, "M7,3 H25 V29 H7 Z M16,9 H16.1", "#FFFFFF", true);
            Draw(_device, "M11,21 A5,5 0 1 1 21,21 A5,5 0 1 1 11,21 Z", "#FFFFFF");
        }
    }

    void DrawSky(Weather? w)
    {
        _sky.Children.Clear();
        var code = w?.Code ?? 3;
        var day = w?.Day ?? true;
        var rain = code is (>= 51 and <= 67) or (>= 80 and <= 82);
        var snow = code is (>= 71 and <= 77) or 85 or 86;
        var (a, b) = code >= 95 ? ("#2B2350", "#5B4A8A") : rain ? ("#2C3E66", "#4A6AA0") : snow ? ("#5476AC", "#8EAAD4")
            : code >= 3 ? ("#475D78", "#718AA5") : day ? ("#2574E0", "#45B8E8") : ("#141E50", "#3D4196");
        _weather.Background = Gradient(a, b);
        _temp.Foreground = _place.Foreground = Brushes.White;

        if (code <= 2 && day)
        {
            var sun = code == 0 ? "M9,16 A7,7 0 1 1 23,16 A7,7 0 1 1 9,16 Z" : "M17,9 A6,6 0 1 1 29,9 A6,6 0 1 1 17,9 Z";
            Draw(_sky, sun, "#FFD43B");
            if (code == 0) Draw(_sky, "M16,2 V5 M16,27 V30 M2,16 H5 M27,16 H30 M6,6 L8,8 M24,24 L26,26 M26,6 L24,8 M8,24 L6,26", "#FFD43B", true);
        }
        else if (code <= 2) Draw(_sky, "M20,4 A12,12 0 1 0 28,22 A10,10 0 0 1 20,4 Z", "#FFF3BF");
        if (code > 0) Draw(_sky, "M8,25 A6,6 0 0 1 9,13 A8,8 0 0 1 24,14 A5.5,5.5 0 0 1 24,25 Z", "#F1F5FB");
        if (rain) Draw(_sky, "M11,28 L10,31 M17,28 L16,31 M23,28 L22,31", "#8ED0FF", true);
        if (snow) Draw(_sky, "M10,29 H10.1 M16,31 H16.1 M22,29 H22.1", "#FFFFFF", true);
        if (code is 45 or 48) Draw(_sky, "M5,28 H24 M10,31 H28", "#E3E9F2", true);
        if (code >= 95) Draw(_sky, "M17,18 L11,26 H16 L14,32 L23,22 H18 L21,18 Z", "#FFD43B");
    }

    public void ShowVolume()
    {
        var state = Audio.State();
        var key = state?.ToString() ?? "";
        if (key == _volumeKey) return;
        _volumeKey = key;
        var level = state?.Level ?? 0;
        var muted = state?.Muted ?? true;
        _level.Text = state is null ? "н/д" : $"{level * 100:0}%";
        _volumeHint.Text = state is null ? "нет устройства" : muted ? "звук выключен" : "громкость";
        _volumeBadge.Background = muted ? Gradient("#E0525F", "#A82F4A") : Gradient("#9B51E0", "#4A2FD0");
        _speaker.Children.Clear();
        Draw(_speaker, "M2,11 H8 L16,4 V28 L8,21 H2 Z", "#FFFFFF");
        if (muted) Draw(_speaker, "M21,12 L29,20 M29,12 L21,20", "#FFFFFF", true);
        else
        {
            if (level > 0) Draw(_speaker, "M20,12 Q23,16 20,20", "#FFFFFF", true);
            if (level > 0.33) Draw(_speaker, "M23,9 Q29,16 23,23", "#FFFFFF", true);
            if (level > 0.66) Draw(_speaker, "M26,6 Q35,16 26,26", "#FFFFFF", true);
        }
    }
}
