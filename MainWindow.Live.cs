using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;
using DynamicIsland.Services;
namespace DynamicIsland;

public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Screen { public int Size; public Box Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr m, ref Screen s);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);

    readonly DispatcherTimer _live = new() { Interval = TimeSpan.FromMilliseconds(500) };
    readonly ScaleTransform[] _bars = { new(), new(), new() };
    FileSystemWatcher? _watcher;
    DateTime _bannerUntil;
    int _tab;
    bool _primed, _equalizing;
    string _lastTrack = "", _lastDevice = "", _lastPower = "";
    (float Level, bool Muted)? _lastVolume;
    ImageSource? _tinted;
    ToolsPanel? _tools;
    bool _retint;

    void InitLive()
    {
        _tools = new ToolsPanel(_s);
        Details.Children.Add(_tools);
        DockPanel.SetDock(_tools.Badge, Dock.Right);
        ClockRow.Children.Insert(0, _tools.Badge);
        foreach (var (icon, name) in new[] { ("\uE8D6", "Музыка"), ("\uE9D9", "Система"), ("\uE71D", "Приложения"), ("\uE73A", "Задачи"), ("\uE706", "Погода и звук"), ("\uE8B7", "Полка и буфер"), ("\uE90F", "Инструменты") })
        {
            var index = Tabs.Children.Count;
            var tab = new Button { Content = icon, ToolTip = name, FontSize = 15, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(2) };
            tab.Click += (_, _) => { _tab = index; _s.LastTab = index; ShowTab(); };
            Tabs.Children.Add(tab);
        }
        foreach (var bar in _bars)
            Eq.Children.Add(new Border { Width = 3, Height = 14, Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(1.5),
                Background = Brushes.MediumSpringGreen, RenderTransform = bar, RenderTransformOrigin = new Point(0.5, 1) });
        foreach (var (name, action) in new (string, Action)[] {
            ("Снимок экрана", () => Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true })),
            ("Блокировка", () => LockWorkStation()), ("Сон", () => SetSuspendState(false, false, false)) })
            Quick.Children.Add(MakeButton(name, action));

        // перетаскивание файла на островок открывает полку
        Island.AllowDrop = true;
        Island.DragEnter += (_, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            if (!_expanded) Toggle();
            _tab = 5; ShowTab();
        };

        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(folder))
        {
            static bool Temp(string? file) => Path.GetExtension(file) is ".crdownload" or ".part" or ".partial";
            _watcher = new FileSystemWatcher(folder) { EnableRaisingEvents = true };
            _watcher.Renamed += (_, e) => { if (Temp(e.OldName) && !Temp(e.Name)) Dispatcher.BeginInvoke(() => Banner("\uE896", "Загружено: " + e.Name)); };
        }
        _live.Tick += (_, _) => LiveTick();
        _live.Start();
        _tab = Math.Clamp(_s.LastTab, 0, 6);
        ShowTab();
    }

    void ShowTab()
    {
        bool[] enabled = { _s.Media, _s.Monitoring, _s.Extra && _s.ShowApps, _s.Tasks, _s.Extra, _s.ShowShelf, _s.ShowTools };
        if (!enabled[_tab]) _tab = Math.Max(0, Array.IndexOf(enabled, true));
        Visibility V(int tab) => _tab == tab && enabled[tab] ? Visibility.Visible : Visibility.Collapsed;
        MediaPanel.Visibility = V(0);
        Tiles.Visibility = Net.Visibility = Stats.Visibility = V(1);
        if (V(1) != Visibility.Visible) Processes.Visibility = Visibility.Collapsed;
        Apps.Visibility = V(2); TasksPanel.Visibility = V(3); ExtraPanel.Visibility = V(4); Shelf.Visibility = V(5);
        if (_tools != null) _tools.Visibility = V(6);
        for (var i = 0; i < Tabs.Children.Count; i++)
        {
            var tab = (Button)Tabs.Children[i];
            tab.Visibility = enabled[i] ? Visibility.Visible : Visibility.Collapsed;
            tab.Background = i == _tab ? new SolidColorBrush(Color.FromArgb(120, AccentColor.R, AccentColor.G, AccentColor.B)) : Brushes.Transparent;
        }
        ApplyMetrics();
    }

    void Banner(string icon, string text)
    {
        if (_expanded) return;
        _bannerUntil = DateTime.Now.AddSeconds(3);
        BannerIcon.Text = icon; BannerText.Text = text;
        ClockRow.Visibility = KaraokeRow.Visibility = Visibility.Collapsed;
        BannerRow.Visibility = Visibility.Visible;
        BannerRow.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)));
        Island.BeginAnimation(WidthProperty, Anim(340));
    }
    void EndBanner()
    {
        _bannerUntil = default; _width = 0;
        BannerRow.Visibility = Visibility.Collapsed;
    }

    void LiveTick()
    {
        if (_bannerUntil != default && DateTime.Now > _bannerUntil) { EndBanner(); ShowLine(); }
        CheckFullscreen();
        var volume = Audio.State();
        var device = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
        var power = Hardware.Battery();
        var track = _track is { Playing: true } t ? $"{t.Title} — {t.Artist}" : _lastTrack;
        if (_primed)
        {
            if (track != _lastTrack) Banner("\uE8D6", track);
            if (volume != _lastVolume && volume is { } v) Banner(v.Muted ? "\uE74F" : "\uE767", v.Muted ? "Звук выключен" : $"Громкость {v.Level * 100:0}%");
            if (device != _lastDevice) _ = DeviceBannerAsync(device);
            if (power.Contains("сеть") != _lastPower.Contains("сеть")) Banner("\uE83E", power);
        }
        (_lastTrack, _lastVolume, _lastDevice, _lastPower, _primed) = (track, volume, device, power, true);
        Equalize(_track is { Playing: true } && Island.IsVisible && _s.Animations);
        Tint();
    }
    async Task DeviceBannerAsync(string id)
    {
        try { if (id != "") Banner("\uE7F6", (await DeviceInformation.CreateFromIdAsync(id)).Name.Split(" (")[0]); }
        catch (Exception) { } // устройство успели отключить
    }

    void CheckFullscreen()
    {
        var h = GetForegroundWindow();
        var name = new StringBuilder(64); GetClassName(h, name, 64);
        var monitor = MonitorFromWindow(h, 2);
        var screen = new Screen { Size = Marshal.SizeOf<Screen>() };
        var full = (_s.AutoHide || _s.GameMode) && !_expanded && _call == null && h != _handle && name.ToString() is not ("Progman" or "WorkerW")
            && monitor == MonitorFromWindow(_handle, 2) && !IsZoomed(h)
            && GetMonitorInfo(monitor, ref screen) && GetWindowRect(h, out var r)
            && r.L <= screen.Monitor.L && r.T <= screen.Monitor.T && r.R >= screen.Monitor.R && r.B >= screen.Monitor.B;
        _game = full && _s.GameMode;
        Island.Visibility = full && !_game ? Visibility.Hidden : Visibility.Visible;
    }

    void Equalize(bool playing)
    {
        if (playing == _equalizing) return;
        _equalizing = playing;
        Eq.Visibility = playing ? Visibility.Visible : Visibility.Collapsed;
        for (var i = 0; i < _bars.Length; i++)
        {
            DoubleAnimation? a = null;
            if (playing)
            {
                a = new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(300 + i * 110)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                Timeline.SetDesiredFrameRate(a, 20);
            }
            _bars[i].BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
    }

    // рамка островка берёт средний цвет обложки
    void Tint()
    {
        var cover = _track?.Cover;
        if (!_retint && ReferenceEquals(cover, _tinted)) return;
        _retint = false;
        _tinted = cover;
        var color = Color.FromArgb(110, AccentColor.R, AccentColor.G, AccentColor.B);
        if (cover != null)
        {
            var one = new TransformedBitmap(cover, new ScaleTransform(1.0 / cover.PixelWidth, 1.0 / cover.PixelHeight));
            var pixel = new byte[4];
            new FormatConvertedBitmap(one, PixelFormats.Bgra32, null, 0).CopyPixels(pixel, 4, 0);
            color = Color.FromRgb(pixel[2], pixel[1], pixel[0]);
        }
        Island.BorderBrush = new SolidColorBrush(color);
        Island.BorderThickness = new Thickness(cover == null ? 1 : 1.8);
    }
}
