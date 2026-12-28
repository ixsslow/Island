using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace DynamicIsland;

public class AppDock : Border
{
    delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out int value, int size);

    record Win(IntPtr Handle, int Pid, string Title, bool Minimized);
    readonly WrapPanel _panel = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    string? _key;
    static readonly Dictionary<int, string> _names = new();

    public AppDock()
    {
        CornerRadius = new CornerRadius(20); Padding = new Thickness(8); Margin = new Thickness(3, 4, 3, 6);
        Background = new SolidColorBrush(Color.FromArgb(34, 128, 128, 128));
        var all = new Button { Content = "Свернуть всё" };
        all.SetResourceReference(StyleProperty, "Text");
        all.Click += (_, _) => { foreach (var w in OpenWindows()) ShowWindowAsync(w.Handle, 6); Render(); };
        DockPanel.SetDock(all, Dock.Right);
        var header = new DockPanel { Children = { all, new TextBlock { Text = "Открытые приложения", FontSize = 11, Opacity = 0.65, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) } } };
        Child = new StackPanel { Children = { header, _panel } };
        MouseLeftButtonDown += (_, e) => e.Handled = true;
        _timer.Tick += (_, _) => { if (!IsMouseOver) Render(); };
        IsVisibleChanged += (_, _) => { _timer.IsEnabled = IsVisible; if (IsVisible) Render(); };
    }

    static List<Win> OpenWindows()
    {
        var list = new List<Win>();
        EnumWindows((h, _) =>
        {
            // только обычные окна, как на панели задач
            if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero || (GetWindowLong(h, -20) & 0x80) != 0) return true;
            if (DwmGetWindowAttribute(h, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;
            var buffer = new StringBuilder(256);
            GetWindowText(h, buffer, buffer.Capacity);
            GetWindowThreadProcessId(h, out var pid);
            var title = buffer.ToString();
            if (title != "" && title != "Program Manager" && pid != Environment.ProcessId) list.Add(new Win(h, (int)pid, title, IsIconic(h)));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    void Render()
    {
        var windows = OpenWindows().OrderBy(w => w.Pid).ThenBy(w => w.Handle.ToInt64()).ToList();
        var key = string.Join("|", windows);
        if (key == _key) return;
        _key = key;
        _panel.Children.Clear();
        foreach (var w in windows) _panel.Children.Add(Tile(w));
    }

    static void Switch(IntPtr h)
    {
        if (IsIconic(h)) ShowWindowAsync(h, 9);
        SetForegroundWindow(h);
    }

    Border Tile(Win w)
    {
        if (!_names.TryGetValue(w.Pid, out var name))
        {
            try { using var p = Process.GetProcessById(w.Pid); name = _names[w.Pid] = p.ProcessName; }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { name = "?"; }
        }
        var icon = ProcessPanel.IconFor(name);
        FrameworkElement picture = icon != null ? new Image { Source = icon } : new Border
        {
            CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.FromRgb(70, 120, 220)),
            Child = new TextBlock { Text = name[..1].ToUpper(), FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        picture.Width = picture.Height = 32;
        picture.Opacity = w.Minimized ? 0.45 : 1;
        var scale = new ScaleTransform();
        picture.RenderTransform = scale; picture.RenderTransformOrigin = new Point(0.5, 1);
        var dot = new Border { Width = 4, Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 2, 0, 0),
            Background = new SolidColorBrush(w.Minimized ? Colors.Transparent : Color.FromRgb(76, 155, 255)) };
        var label = new TextBlock { Text = name, FontSize = 9.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var tile = new Border { Width = 62, Padding = new Thickness(2, 10, 2, 3), Background = Brushes.Transparent, Cursor = Cursors.Hand,
            ToolTip = w.Title, Child = new StackPanel { Children = { picture, label, dot } } };

        // увеличение под курсором, как в доке
        void Zoom(double k)
        {
            var a = new DoubleAnimation(k, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase() };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, a); scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        tile.MouseEnter += (_, _) => Zoom(1.3);
        tile.MouseLeave += (_, _) => Zoom(1);

        void Close() => PostMessage(w.Handle, 0x10, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE: программа может спросить о сохранении
        tile.MouseLeftButtonDown += (_, e) => { e.Handled = true; Switch(w.Handle); };
        tile.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; Close(); } };
        var menu = new ContextMenu();
        foreach (var (header, action) in new (string, Action)[] {
            ("Переключиться", () => Switch(w.Handle)), ("Свернуть", () => ShowWindowAsync(w.Handle, 6)),
            ("Развернуть", () => { ShowWindowAsync(w.Handle, 3); SetForegroundWindow(w.Handle); }), ("Закрыть", () => Close()) })
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        tile.ContextMenu = menu;
        return tile;
    }
}
