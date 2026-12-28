using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.Services;
namespace DynamicIsland;

public partial class MainWindow : Window
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    readonly SystemMetrics _metrics = new();
    readonly MediaService _media = new();
    readonly Settings _s = Settings.Load();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Stopwatch _watch = new();
    readonly HashSet<Todo> _reminded = new();
    HwData? _data; Hardware? _hw; string _hwText = "Чтение датчиков…";
    SettingsWindow? _settings;
    bool _expanded, _busy;

    public MainWindow()
    {
        InitializeComponent();
        Height = 110;
        Left = _s.X ?? (SystemParameters.PrimaryScreenWidth - Width) / 2; Top = _s.Y ?? 6;
        // монитор могли отключить
        if (Left + Width / 2 < SystemParameters.VirtualScreenLeft || Left + Width / 2 > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth ||
            Top < SystemParameters.VirtualScreenTop || Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40)
        { Left = (SystemParameters.PrimaryScreenWidth - Width) / 2; Top = 6; }
        Island.MouseEnter += (_, _) => Zoom(1.04);
        Island.MouseLeave += (_, _) => Zoom(1);
        Island.MouseLeftButtonDown += (_, _) =>
        {
            double x = Left, y = Top;
            DragMove();
            if (Math.Abs(Left - x) < 3 && Math.Abs(Top - y) < 3) Toggle();
            else { _s.X = Left; _s.Y = Top; _s.Save(); }
        };
        Apply(); ShowTasks(); BuildQuick(); InitLyrics(); InitLive(); InitCalls();
        foreach (var (tile, byMemory) in new[] { (CpuTile, false), (RamTile, true) })
        {
            tile.Cursor = Cursors.Hand; tile.ToolTip = "Показать процессы";
            tile.MouseLeftButtonDown += (_, e) => { e.Handled = true; Processes.Toggle(byMemory); };
        }
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
        Loaded += async (_, _) => await RefreshAsync();
        Closed += (_, _) => { _s.Save(); if (!_busy) _hw?.Dispose(); Application.Current.Shutdown(); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var src = (HwndSource)PresentationSource.FromVisual(this);
        src.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg == 0x312) { if ((int)w == 2) SearchWindow.Toggle(); else Toggle(); handled = true; }
            return IntPtr.Zero;
        });
        _handle = src.Handle; RegisterKey();
        RegisterHotKey(src.Handle, 2, 0x3, 0x20);
    }

    void Apply()
    {
        static Visibility V(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
        Island.LayoutTransform = new ScaleTransform(_s.Scale, _s.Scale);
        var bg = _s.Light ? Color.FromRgb(245, 245, 247) : Colors.Black;
        bg.A = (byte)(_s.Opacity * 255);
        Island.Background = new SolidColorBrush(bg);
        Resources["Fg"] = _s.Light ? Brushes.Black : Brushes.White;
        MediaPanel.Visibility = V(_s.Media); Stats.Visibility = Tiles.Visibility = V(_s.Monitoring);
        Net.Visibility = V(_s.Monitoring);
        if (!_s.Monitoring) Processes.Visibility = Visibility.Collapsed; TasksPanel.Visibility = V(_s.Tasks); ExtraPanel.Visibility = Apps.Visibility = V(_s.Extra);
        ShowTab();
        ApplyStyle();
        _callTimer.IsEnabled = _s.Calls;
        if (!_s.Calls) ShowCall(null);
        _extraAt = default; RegisterKey();
    }

    void ShowTasks()
    {
        List.Children.Clear();
        foreach (var t in _s.Items)
        {
            var box = new CheckBox { Content = new TextBlock { Text = t.Text }, IsChecked = t.Done };
            box.Click += (_, _) => { t.Done = box.IsChecked == true; _s.Save(); };
            List.Children.Add(box);
        }
    }
    void Input_KeyDown(object s, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(Input.Text)) return;
        _s.Items.Add(new Todo { Text = Input.Text.Trim() });
        Input.Clear(); _s.Save(); ShowTasks();
    }
    void Clear_Click(object s, RoutedEventArgs e) { _s.Items.RemoveAll(t => t.Done); _s.Save(); ShowTasks(); }
    void Watch_Click(object s, RoutedEventArgs e)
    {
        if (_watch.IsRunning) _watch.Reset(); else _watch.Start();
        Watch.Content = _watch.IsRunning ? "Стоп" : "Секундомер";
    }
    void Notify(string text)
    {
        SystemSounds.Exclamation.Play();
        if (!_expanded) Toggle();
        Dispatcher.BeginInvoke(() => MessageBox.Show(this, text, "Напоминание"));
    }
    void Settings_Click(object s, RoutedEventArgs e)
    {
        if (_settings is { IsLoaded: true }) { _settings.Activate(); return; }
        _settings = new SettingsWindow(_s, Apply); _settings.Show();
    }

    int ms => _s.Animations ? 280 : 0;
    DoubleAnimation Anim(double to) =>
        new(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };

    void Zoom(double k)
    {
        Scale.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(k));
        Scale.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(k));
    }

    void Toggle()
    {
        _expanded = !_expanded;
        EndBanner(); Island.Visibility = Visibility.Visible;
        Height = _expanded ? 850 : _call != null ? 160 : 110;
        Details.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;
        Details.BeginAnimation(OpacityProperty, Anim(_expanded ? 1 : 0));
        Island.BeginAnimation(WidthProperty, Anim(_expanded ? 380 : 230));
        Island.CornerRadius = new CornerRadius(_expanded ? 30 : 18);
        ShowLine();
        _ = RefreshAsync();
    }

    async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var load = _metrics.Cpu();
            var cpu = load is { } c ? $"{c:0}%" : "н/д";
            var ram = _metrics.Ram();
            var (down, up) = _metrics.Network();
            Clock.Text = DateTime.Now.ToString("HH:mm  ddd, d MMM");
            Indicator.Text = _watch.IsRunning ? $"{_watch.Elapsed:hh\\:mm\\:ss}" : _s.Monitoring ? $"CPU {cpu}" : "";
            if (_game) { Clock.Text = $"CPU {cpu}  GPU {_data?.GpuLoad:0}%  {_data?.GpuTemp:0}°C"; Indicator.Text = ""; }
            var now = DateTime.Now.ToString("HH:mm");
            foreach (var due in _s.Items.Where(i => !i.Done && i.Text.StartsWith(now + " ") && !_reminded.Contains(i)).ToList())
            { _reminded.Add(due); Notify(due.Text); }
            if (NeedSensors())
                try { _data = await Task.Run(() => (_hw ??= new Hardware()).Read()); _hwText = _data.Disks; }
                catch (Exception ex) { _hwText = "Датчики недоступны: " + ex.Message; }
            CpuTile.Push(load); GpuTile.Push(_data?.GpuLoad); RamTile.Push(ram is { } m0 ? m0.UsedGb / m0.TotalGb * 100 : null);
            CheckHeat();
            if (_expanded && _s.Monitoring)
            {
            CpuTile.Set(load, _data?.CpuTemp is { } ct ? $"{ct:0}°C" : "темп. н/д", _s.Animations);
            var gpu = _data?.GpuTemp is { } gt ? $"{gt:0}°C" : "темп. н/д";
            if (_data?.VramMb is { } vm)
                gpu += $"\nVRAM {vm / 1024:0.0}" + (_data.VramTotalMb is { } vt ? $"/{vt / 1024:0}" : "") + " ГБ";
            GpuTile.Set(_data?.GpuLoad, gpu, _s.Animations);
            RamTile.Set(ram is { } mem ? mem.UsedGb / mem.TotalGb * 100 : null, ram is { } size ? $"{size.UsedGb:0.0}/{size.TotalGb:0.0} ГБ" : "н/д", _s.Animations);
            }
            if (_expanded && _s.Monitoring) Net.Update(down, up, _s.Animations);
            Stats.Text = string.Join("\n", new[] { _hwText, Hardware.Battery() }.Where(x => x != ""));

            _ = RefreshExtraAsync();
            var t = _s.Media ? await _media.GetAsync() : null;
            _ = UpdateLyricsAsync(t);
            TrackTitle.Text = t?.Title ?? "Ничего не играет";
            Artist.Text = t?.Artist ?? "";
            Cover.Source = t?.Cover;
            Cover.Visibility = t?.Cover is null ? Visibility.Collapsed : Visibility.Visible;
            Progress.Value = t?.Progress ?? 0;
            Play.Content = t?.Playing == true ? "\uE769" : "\uE768";
        }
        catch (Exception ex)
        {
            if (Artist.Text != ex.Message) App.Log(ex);
            TrackTitle.Text = "Данные недоступны"; Artist.Text = ex.Message;
        }
        finally { _busy = false; }
    }

    async Task Control(Func<Task> action)
    {
        try { await action(); await RefreshAsync(); }
        catch (Exception ex) { Artist.Text = ex.Message; }
    }
    async void Prev_Click(object s, RoutedEventArgs e) => await Control(_media.PreviousAsync);
    async void Play_Click(object s, RoutedEventArgs e) => await Control(_media.ToggleAsync);
    async void Next_Click(object s, RoutedEventArgs e) => await Control(_media.NextAsync);

    void Exit_Click(object s, RoutedEventArgs e) => Close();
}
