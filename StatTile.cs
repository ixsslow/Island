using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace DynamicIsland;

public class StatTile : Border
{
    readonly System.Windows.Shapes.Path _icon = new() { Width = 40, Height = 28, StrokeThickness = 1.4, HorizontalAlignment = HorizontalAlignment.Center, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    readonly TextBlock _percent = Label(19), _name = Label(11), _detail = Label(10);
    readonly System.Windows.Shapes.Polyline _graph = new() { Width = 88, Height = 22, StrokeThickness = 1.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
    readonly Queue<double> _history = new();
    readonly ScaleTransform _scale = new(0, 1);
    readonly Border _bar = new() { CornerRadius = new CornerRadius(2) };
    string _kind = "";

    static TextBlock Label(double size) => new() { FontSize = size, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };

    public StatTile()
    {
        CornerRadius = new CornerRadius(18); Padding = new Thickness(8, 10, 8, 10); Margin = new Thickness(3);
        Background = new SolidColorBrush(Color.FromArgb(34, 128, 128, 128));
        _percent.FontWeight = FontWeights.Bold; _detail.Opacity = 0.65;
        _bar.RenderTransform = _scale;
        var track = new Border { Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(4, 6, 4, 0),
            Background = new SolidColorBrush(Color.FromArgb(60, 128, 128, 128)), Child = _bar };
        var panel = new StackPanel();
        foreach (var child in new UIElement[] { _icon, _percent, _name, _detail, _graph, track }) panel.Children.Add(child);
        Child = panel;
    }

    public string Kind
    {
        get => _kind;
        set
        {
            _kind = _name.Text = value;
            _icon.Data = Geometry.Parse(value switch
            {
                // процессор с ножками
                "CPU" => "M10,4 H30 V24 H10 Z M15,9 H25 V19 H15 Z M14,4 V1 M20,4 V1 M26,4 V1 M14,24 V27 M20,24 V27 M26,24 V27 M10,8 H6 M10,14 H6 M10,20 H6 M30,8 H34 M30,14 H34 M30,20 H34",
                // видеокарта с двумя вентиляторами
                "GPU" => "M2,2 V27 M2,5 H38 V21 H2 M8,21 V25 H24 V21 M9,13 A5.5,5.5 0 1 1 20,13 A5.5,5.5 0 1 1 9,13 M23,13 A5.5,5.5 0 1 1 34,13 A5.5,5.5 0 1 1 23,13 M14.5,12 V14 M28.5,12 V14",
                // планка памяти
                _ => "M3,7 H37 V21 H23 V19 H19 V21 H3 Z M7,11 H12 V16 H7 Z M15,11 H20 V16 H15 Z M23,11 H28 V16 H23 Z M31,11 H34 V16 H31 Z M6,21 V24 M11,21 V24 M16,21 V24 M26,21 V24 M30,21 V24 M34,21 V24"
            });
        }
    }

    public void Push(double? value)
    {
        if (value is not { } v) return;
        _history.Enqueue(v);
        while (_history.Count > 60) _history.Dequeue();
        if (IsVisible) _graph.Points = new PointCollection(_history.Select((y, i) => new Point(i * 88 / 59.0, 21 - y * 0.2)));
    }

    public void Set(double? load, string detail, bool animate)
    {
        var color = load switch { null => Colors.Gray, < 60 => Color.FromRgb(70, 210, 135), < 85 => Color.FromRgb(245, 175, 50), _ => Color.FromRgb(255, 85, 95) };
        _icon.Stroke = _bar.Background = new SolidColorBrush(color);
        _icon.Fill = new SolidColorBrush(Color.FromArgb(45, color.R, color.G, color.B));
        _graph.Stroke = _bar.Background;
        _percent.Text = load is { } v ? $"{v:0}%" : "н/д";
        _detail.Text = detail;
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation((load ?? 0) / 100, TimeSpan.FromMilliseconds(animate ? 500 : 0)));
    }
}
