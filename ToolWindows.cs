using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace DynamicIsland;

public class ScreenOverlay : Window
{
    [StructLayout(LayoutKind.Sequential)] struct Spot { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Spot p);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);

    public ScreenOverlay(bool ruler, Action<string> done)
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Topmost = true; ShowInTaskbar = false; Cursor = Cursors.Cross;
        Background = new SolidColorBrush(Color.FromArgb((byte)(ruler ? 40 : 1), 0, 0, 0));
        Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;
        var box = new System.Windows.Shapes.Rectangle { Stroke = Brushes.DeepSkyBlue, StrokeThickness = 1 };
        var canvas = new Canvas { Children = { box } };
        Content = canvas;
        Spot start = default; Point from = default; var dragging = false;
        MouseLeftButtonDown += (_, e) => { GetCursorPos(out start); from = e.GetPosition(this); dragging = true; CaptureMouse(); };
        MouseMove += (_, e) =>
        {
            if (!ruler || !dragging) return;
            var to = e.GetPosition(this);
            Canvas.SetLeft(box, Math.Min(from.X, to.X)); Canvas.SetTop(box, Math.Min(from.Y, to.Y));
            box.Width = Math.Abs(to.X - from.X); box.Height = Math.Abs(to.Y - from.Y);
        };
        MouseLeftButtonUp += async (_, _) =>
        {
            if (!dragging) return;
            dragging = false;
            GetCursorPos(out var end);
            Close();
            string text;
            if (ruler) text = $"{Math.Abs(end.X - start.X)} × {Math.Abs(end.Y - start.Y)} px";
            else
            {
                await Task.Delay(100); // ждём, пока затемнение исчезнет
                var dc = GetDC(IntPtr.Zero);
                var c = GetPixel(dc, end.X, end.Y);
                ReleaseDC(IntPtr.Zero, dc);
                text = $"#{c & 255:X2}{(c >> 8) & 255:X2}{(c >> 16) & 255:X2}";
            }
            try { Clipboard.SetText(text); } catch (ExternalException) { }
            done(text);
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
}

public class SearchWindow : Window
{
    static SearchWindow? _current;
    List<(string Name, string File)> _index = new();
    readonly ListBox _list = new() { Background = Brushes.Transparent, Foreground = Brushes.White, BorderThickness = new Thickness(0), MaxHeight = 320 };
    readonly TextBox _input = new() { FontSize = 20, Padding = new Thickness(8), Background = Brushes.Transparent, Foreground = Brushes.White, CaretBrush = Brushes.White };

    public static void Toggle()
    {
        if (_current != null) { _current.Close(); return; }
        _current = new SearchWindow(); _current.Show(); _current.Activate();
    }

    SearchWindow()
    {
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false;
        Width = 520; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(28, 28, 30));
        Content = new StackPanel { Margin = new Thickness(10), Children = { _input, _list } };
        var closing = false;
        Closing += (_, _) => closing = true;
        Closed += (_, _) => _current = null;
        Deactivated += (_, _) => { if (!closing) Close(); };
        Loaded += async (_, _) => { _input.Focus(); _index = await Task.Run(() => Index()); Fill(); };
        _input.TextChanged += (_, _) => Fill();
        _input.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.Enter) Run();
            else if (e.Key == Key.Down) _list.SelectedIndex = Math.Min(_list.SelectedIndex + 1, _list.Items.Count - 1);
            else if (e.Key == Key.Up) _list.SelectedIndex = Math.Max(_list.SelectedIndex - 1, 0);
        };
        _list.MouseDoubleClick += (_, _) => Run();
    }

    static List<(string, string)> Index()
    {
        var result = new List<(string, string)>();
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 3 };
        static string Dir(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        foreach (var folder in new[] { Dir(Environment.SpecialFolder.CommonStartMenu), Dir(Environment.SpecialFolder.StartMenu), Dir(Environment.SpecialFolder.DesktopDirectory),
            Dir(Environment.SpecialFolder.MyDocuments), Path.Combine(Dir(Environment.SpecialFolder.UserProfile), "Downloads") })
            if (Directory.Exists(folder))
                result.AddRange(Directory.EnumerateFiles(folder, "*", options).Take(4000)
                    .Select(f => (f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(f) : Path.GetFileName(f), f)));
        return result;
    }

    void Add(string label, Action action) => _list.Items.Add(new ListBoxItem { Content = label, Tag = action, Foreground = Brushes.White });
    static void Start(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });

    void Fill()
    {
        _list.Items.Clear();
        var q = _input.Text.Trim();
        if (q == "") return;
        if (q.All(c => "0123456789+-*/().% ,".Contains(c)) && q.Any(c => "+-*/%".Contains(c)))
            try
            {
                var value = Convert.ToString(new DataTable().Compute(q.Replace(',', '.'), null), CultureInfo.InvariantCulture)!;
                Add($"= {value}   (Enter: скопировать)", () => Clipboard.SetText(value));
            }
            catch (Exception) { } // выражение ещё не дописано
        foreach (var (name, file) in _index.Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(7))
            Add(name, () => Start(file));
        Add("Искать в интернете: " + q, () => Start("https://www.google.com/search?q=" + Uri.EscapeDataString(q)));
        _list.SelectedIndex = 0;
    }

    void Run()
    {
        if (_list.SelectedItem is not ListBoxItem { Tag: Action action }) return;
        try { action(); } catch (Exception ex) { MessageBox.Show(ex.Message); return; }
        if (IsActive) Close();
    }
}
