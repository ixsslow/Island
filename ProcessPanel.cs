using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace DynamicIsland;

public class ProcessPanel : StackPanel
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[]? small, uint count);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    record Item(string Name, int Count, double Cpu, long Memory, bool Windowed, bool Closable);
    static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
        { "System", "Registry", "Memory Compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "dwm", "fontdrvhost", "explorer", "sihost" };
    static readonly int Session = Process.GetCurrentProcess().SessionId;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly Dictionary<int, TimeSpan> _times = new();
    static readonly Dictionary<string, ImageSource?> _icons = new();
    readonly HashSet<string> _asked = new();
    readonly HashSet<int> _denied = new();
    List<Item> _items = new();
    DateTime _last; bool _byMemory, _busy; string? _confirm; string _error = "";

    public ProcessPanel()
    {
        Visibility = Visibility.Collapsed;
        _timer.Tick += async (_, _) => await RefreshAsync(false);
        IsVisibleChanged += async (_, _) => { _timer.IsEnabled = IsVisible; if (IsVisible) await RefreshAsync(true); };
        MouseLeave += (_, _) => { if (_confirm != null) { _confirm = null; Render(); } };
        MouseLeftButtonDown += (_, e) => e.Handled = true;
    }

    public void Toggle(bool byMemory)
    {
        var hide = Visibility == Visibility.Visible && _byMemory == byMemory;
        _byMemory = byMemory; _confirm = null; _error = "";
        Visibility = hide ? Visibility.Collapsed : Visibility.Visible;
        if (!hide) Render();
    }

    async Task RefreshAsync(bool force)
    {
        // под курсором список не перестраивается, чтобы не нажать не туда
        if (_busy || (!force && IsMouseOver)) return;
        _busy = true;
        try
        {
            _items = await Task.Run(() => Sample());
            _asked.RemoveWhere(n => _items.All(i => i.Name != n));
        }
        catch (Exception e) { _error = "Список недоступен: " + e.Message; }
        finally { _busy = false; }
        Render();
    }

    List<Item> Sample()
    {
        var now = DateTime.UtcNow;
        var total = (now - _last).TotalSeconds * Environment.ProcessorCount;
        _last = now;
        var rows = new List<(string Name, double Cpu, long Memory, bool Window, bool Mine)>();
        var alive = new Dictionary<int, TimeSpan>();
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                if (p.Id == 0) continue;
                try
                {
                    double cpu = 0;
                    if (!_denied.Contains(p.Id))
                    try
                    {
                        var time = alive[p.Id] = p.TotalProcessorTime;
                        if (_times.TryGetValue(p.Id, out var before)) cpu = Math.Max(0, (time - before).TotalSeconds / total * 100);
                    }
                    catch (Win32Exception) { _denied.Add(p.Id); } // защищённый процесс
                    rows.Add((p.ProcessName, cpu, p.WorkingSet64, p.MainWindowHandle != IntPtr.Zero, p.SessionId == Session && p.Id != Environment.ProcessId));
                }
                catch (InvalidOperationException) { } // уже завершился
            }
        _times.Clear();
        foreach (var pair in alive) _times[pair.Key] = pair.Value;
        return rows.GroupBy(r => r.Name).Select(g => new Item(g.Key, g.Count(), g.Sum(r => r.Cpu), g.Sum(r => r.Memory),
            g.Any(r => r.Window), g.All(r => r.Mine) && !Protected.Contains(g.Key))).ToList();
    }

    void Render()
    {
        Children.Clear();
        Children.Add(new TextBlock { Text = _error != "" ? _error : _byMemory ? "Больше всего занимают память" : "Больше всего нагружают процессор",
            FontSize = 11, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 0, 0, 2) });
        var top = (_byMemory ? _items.OrderByDescending(i => i.Memory) : _items.OrderByDescending(i => i.Cpu).ThenByDescending(i => i.Memory)).Take(6).ToList();
        foreach (var item in top)
            Children.Add(Row(item, _byMemory ? item.Memory / (double)Math.Max(1, top[0].Memory) : item.Cpu / 100));
    }

    Border Row(Item item, double share)
    {
        var dock = new DockPanel();
        var close = new Button { Content = "✕", MinWidth = 28, Height = 28, Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0),
            Style = (Style)FindResource("Text"), Visibility = item.Closable ? Visibility.Visible : Visibility.Hidden };
        if (_confirm == item.Name)
        {
            close.Content = _asked.Contains(item.Name) ? "Принудительно?" : item.Windowed ? "Закрыть?" : "Завершить?";
            close.Padding = new Thickness(8, 0, 8, 0);
            close.Background = new SolidColorBrush(Color.FromRgb(210, 55, 65));
        }
        close.Click += (_, _) =>
        {
            if (_confirm != item.Name) _confirm = item.Name;
            else { _confirm = null; CloseApp(item); }
            Render();
        };
        DockPanel.SetDock(close, Dock.Right); dock.Children.Add(close);
        var usage = new TextBlock { Text = $"{item.Cpu:0}%\n{item.Memory / 1048576.0:N0} МБ", FontSize = 10, Width = 60, TextAlignment = TextAlignment.Right };
        DockPanel.SetDock(usage, Dock.Right); dock.Children.Add(usage);
        dock.Children.Add(new Image { Source = IconFor(item.Name), Width = 20, Height = 20, Margin = new Thickness(0, 0, 8, 0) });
        dock.Children.Add(new TextBlock { Text = item.Count > 1 ? $"{item.Name} ({item.Count})" : item.Name,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });

        // фон строки заполняется по мере нагрузки
        share = Math.Clamp(share, 0, 1);
        Color used = Color.FromArgb(80, 76, 155, 255), rest = Color.FromArgb(34, 128, 128, 128);
        var fill = new LinearGradientBrush(new GradientStopCollection { new(used, 0), new(used, share), new(rest, share), new(rest, 1) }, new Point(0, 0), new Point(1, 0));
        return new Border { Child = dock, Background = fill, CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 5, 6, 5), Margin = new Thickness(0, 2, 0, 2) };
    }

    void CloseApp(Item item)
    {
        // первый раз просим окно закрыться, повторно завершаем принудительно
        var force = !_asked.Add(item.Name) || !item.Windowed;
        foreach (var p in Process.GetProcessesByName(item.Name))
            using (p)
            {
                try
                {
                    if (p.SessionId != Session) continue;
                    if (force) p.Kill(); else p.CloseMainWindow();
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException) { _error = $"Не удалось закрыть {item.Name}: {e.Message}"; }
            }
    }

    internal static ImageSource? IconFor(string name)
    {
        if (_icons.TryGetValue(name, out var cached)) return cached;
        ImageSource? image = null;
        foreach (var p in Process.GetProcessesByName(name))
            using (p)
            {
                if (image != null) continue;
                try
                {
                    var large = new IntPtr[1];
                    if (p.MainModule?.FileName is { } path && ExtractIconEx(path, 0, large, null, 1) > 0 && large[0] != IntPtr.Zero)
                    {
                        image = Imaging.CreateBitmapSourceFromHIcon(large[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        DestroyIcon(large[0]);
                    }
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException) { }
            }
        return _icons[name] = image;
    }
}
