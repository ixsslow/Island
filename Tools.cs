using System.Diagnostics;
using System.Media;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Services;
namespace DynamicIsland;

public class ToolsPanel : StackPanel
{
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public readonly StackPanel Badge = new() { Orientation = Orientation.Horizontal };
    readonly System.Windows.Shapes.Ellipse _ring = new() { Width = 16, Height = 16, StrokeThickness = 3, Margin = new Thickness(6, 0, 0, 0),
        RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-90), Visibility = Visibility.Collapsed };
    readonly TextBlock _badgeText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
    readonly TextBlock _result = new() { TextWrapping = TextWrapping.Wrap }, _power = new();
    readonly HashSet<string> _fired = new();
    readonly Settings _s;
    DateTime? _pomodoro, _powerAt;
    bool _rest, _sleep, _awake;

    public ToolsPanel(Settings s)
    {
        _s = s;
        Margin = new Thickness(0, 0, 0, 12);
        Badge.Children.Add(_badgeText); Badge.Children.Add(_ring);
        MouseLeftButtonDown += (_, e) => e.Handled = true;

        Caption("Помодоро: 25 минут работы, 5 отдыха");
        Row(("Старт", () => { _rest = false; _pomodoro = DateTime.Now.AddMinutes(25); }), ("Стоп", () => _pomodoro = null));

        Caption("Встречи сегодня: 15:00 Планёрка https://…");
        Field(s.Meetings, v => s.Meetings = v);
        Caption("Заметки");
        Field(s.Notes, v => s.Notes = v);

        Caption("Переводчик (текст уходит в сервис MyMemory)");
        Row(("Перевести скопированное", Translate));
        Children.Add(_result);

        Caption("Экран");
        Row(("Пипетка", () => new ScreenOverlay(false, t => _result.Text = "Скопировано: " + t).Show()),
            ("Линейка", () => new ScreenOverlay(true, t => _result.Text = "Размер: " + t).Show()),
            ("Поиск (Ctrl+Alt+Пробел)", SearchWindow.Toggle));

        Caption("Таймер питания");
        Row(("Выкл. через 30 мин", () => Plan(30, false)), ("Выкл. через 60", () => Plan(60, false)),
            ("Сон через 30", () => Plan(30, true)), ("Отмена", () => { _powerAt = null; _power.Text = ""; }));
        Children.Add(_power);
        Button? keep = null;
        keep = Make("Не засыпать: выкл", () =>
        {
            _awake = !_awake;
            SetThreadExecutionState(_awake ? 0x80000003u : 0x80000000u);
            ((TextBlock)keep!.Content).Text = _awake ? "Не засыпать: вкл" : "Не засыпать: выкл";
        });
        Children.Add(keep);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Tick();
        timer.Start();
    }

    void Caption(string text) => Children.Add(new TextBlock { Text = text, FontSize = 11, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 10, 0, 4) });
    static Button Make(string text, Action click)
    {
        var button = new Button { Content = new TextBlock { Text = text }, Margin = new Thickness(2) };
        button.SetResourceReference(StyleProperty, "Text");
        button.Click += (_, _) => { try { click(); } catch (Exception ex) { MessageBox.Show(ex.Message); } };
        return button;
    }
    void Row(params (string Text, Action Click)[] buttons)
    {
        var panel = new WrapPanel();
        foreach (var (text, click) in buttons) panel.Children.Add(Make(text, click));
        Children.Add(panel);
    }
    void Field(string value, Action<string> set)
    {
        var box = new TextBox { Text = value, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 64 };
        box.TextChanged += (_, _) => set(box.Text);
        box.LostKeyboardFocus += (_, _) => _s.Save();
        Children.Add(box);
    }
    void Plan(int minutes, bool sleep) { _sleep = sleep; _powerAt = DateTime.Now.AddMinutes(minutes); }

    async void Translate()
    {
        try
        {
            var text = Clipboard.GetText().Trim();
            if (text.Length is 0 or > 450) { _result.Text = "Скопируйте текст до 450 символов"; return; }
            _result.Text = "Перевожу…";
            var pair = text.Any(c => c is (>= 'а' and <= 'я') or (>= 'А' and <= 'Я')) ? "ru|en" : "en|ru";
            using var json = JsonDocument.Parse(await Http.GetStringAsync($"https://api.mymemory.translated.net/get?langpair={Uri.EscapeDataString(pair)}&q={Uri.EscapeDataString(text)}"));
            _result.Text = json.RootElement.GetProperty("responseData").GetProperty("translatedText").GetString();
        }
        catch (Exception ex) { _result.Text = "Перевести не удалось: " + ex.Message; }
    }

    void Tick()
    {
        var now = DateTime.Now;
        var soon = now.AddMinutes(5).ToString("HH:mm");
        foreach (var line in _s.Meetings.Split('\n').Select(l => l.Trim()))
            if (line.StartsWith(soon) && _fired.Add(now.Date + line)) Remind(line);

        var badge = "";
        _ring.Visibility = _pomodoro == null ? Visibility.Collapsed : Visibility.Visible;
        if (_pomodoro is { } end)
        {
            if (end <= now) { _rest = !_rest; end = now.AddMinutes(_rest ? 5 : 25); _pomodoro = end; SystemSounds.Exclamation.Play(); }
            var left = end - now;
            _ring.StrokeDashArray = new DoubleCollection { Math.Max(0, 1 - left.TotalMinutes / (_rest ? 5 : 25)) * 13.6, 100 };
            _ring.Stroke = _rest ? Brushes.MediumSpringGreen : Brushes.Tomato;
            badge = $"{left:mm\\:ss}";
        }
        if (_powerAt is { } at)
        {
            var left = at - now;
            _power.Text = $"{(_sleep ? "Сон" : "Выключение")} через {left:hh\\:mm\\:ss}";
            if (left.TotalSeconds is > 0 and < 60) badge = $"⏻ {left.Seconds} с";
            if (left <= TimeSpan.Zero)
            {
                _powerAt = null; _power.Text = "";
                // без /f: программы с несохранёнными данными не закрываются силой
                if (_sleep) SetSuspendState(false, false, false); else Process.Start("shutdown", "/s /t 0");
            }
        }
        _badgeText.Text = badge;
    }

    static void Remind(string line)
    {
        SystemSounds.Exclamation.Play();
        var url = line.Split(' ').FirstOrDefault(p => p.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
        var panel = new StackPanel { Margin = new Thickness(20) };
        var window = new Window { Title = "Встреча", Content = panel, SizeToContent = SizeToContent.WidthAndHeight, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        var button = new Button { Content = url != null ? "Подключиться" : "Понятно", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 12, 0, 0) };
        button.Click += (_, _) => { if (url != null) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); window.Close(); };
        panel.Children.Add(new TextBlock { Text = "Через 5 минут: " + line, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
        panel.Children.Add(button);
        window.Show();
    }
}
