using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
namespace DynamicIsland;

// Строка, которая при смене текста уплывает вверх, а новая всплывает снизу
public class SlideText : Grid
{
    string _text = "";
    public bool Animate { get; set; } = true;
    public SlideText() => ClipToBounds = true;

    public string Text
    {
        get => _text;
        set
        {
            if (value == _text) return;
            _text = value;
            while (Children.Count > 1) Children.RemoveAt(0);
            var old = Children.Count > 0 ? (TextBlock)Children[0] : null;
            var next = new TextBlock { Text = value, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center, RenderTransform = new TranslateTransform() };
            Children.Add(next);
            if (!Animate) { if (old != null) Children.Remove(old); return; }
            Move(next, 18, 0, 0, 1, 10, 0, null);
            if (old != null) Move(old, 0, -18, 1, 0, 0, 10, () => Children.Remove(old));
        }
    }

    static void Move(TextBlock t, double y0, double y1, double o0, double o1, double b0, double b1, Action? done)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        DoubleAnimation A(double a, double b) => new(a, b, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease };
        var blur = new BlurEffect { Radius = b0, RenderingBias = RenderingBias.Performance };
        t.Effect = blur;
        var y = A(y0, y1);
        y.Completed += (_, _) => { t.Effect = null; done?.Invoke(); }; // без размытия в покое
        blur.BeginAnimation(BlurEffect.RadiusProperty, A(b0, b1));
        t.BeginAnimation(OpacityProperty, A(o0, o1));
        t.RenderTransform.BeginAnimation(TranslateTransform.YProperty, y);
    }
}
