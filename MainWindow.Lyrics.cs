using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.Services;
namespace DynamicIsland;

public partial class MainWindow
{
    readonly DispatcherTimer _lyricsTimer = new() { Interval = TimeSpan.FromMilliseconds(150) };
    LyricsResult? _lyrics; Track? _track; DateTime _trackAt, _retryAt; string _lyricsKey = "";

    void InitLyrics()
    {
        LyricsPanel.Visibility = _s.ShowLyrics ? Visibility.Visible : Visibility.Collapsed;
        _lyricsTimer.Tick += (_, _) => ShowLine();
        _lyricsTimer.Start();
    }
    void Lyrics_Click(object s, RoutedEventArgs e)
    {
        _s.ShowLyrics = !_s.ShowLyrics; _s.Save();
        LyricsPanel.Visibility = _s.ShowLyrics ? Visibility.Visible : Visibility.Collapsed;
        _ = UpdateLyricsAsync(_track);
    }
    void SetLyrics(string current, string next = "", string plain = "")
    {
        CurrentLine.Text = current; NextLine.Text = next; PlainText.Text = plain;
        PlainScroll.Visibility = plain == "" ? Visibility.Collapsed : Visibility.Visible;
    }
    async Task UpdateLyricsAsync(Track? t)
    {
        if (!ReferenceEquals(t, _track)) { _track = t; _trackAt = DateTime.Now; }
        _lyricsTimer.IsEnabled = _s.ShowLyrics && t is { Playing: true };
        if (!_lyricsTimer.IsEnabled) ShowLine();
        if (!_s.ShowLyrics) return;
        if (t is null) { _lyricsKey = ""; _lyrics = null; SetLyrics("Ничего не играет"); return; }
        var key = t.Title + "\n" + t.Artist;
        if (key == _lyricsKey || DateTime.Now < _retryAt) return;
        _lyricsKey = key; _lyrics = null; SetLyrics("Ищу текст…");
        try
        {
            var found = await Lyrics.FindAsync(t.Title, t.Artist, t.Duration.TotalSeconds);
            if (key != _lyricsKey) return;
            _lyrics = found;
            if (found.Synced.Count == 0) SetLyrics(found.Plain == "" ? "Текст не найден" : "", "", found.Plain);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _lyricsKey = ""; _retryAt = DateTime.Now.AddSeconds(30); SetLyrics("Не удалось загрузить текст");
        }
    }
    void ShowLine()
    {
        MiniLine.Animate = CurrentLine.Animate = NextLine.Animate = _s.Animations;
        string? compact = null;
        if (_s.ShowLyrics && _s.Media && _track != null && _lyrics is { Synced.Count: > 0 })
        {
            var lines = _lyrics.Synced;
            var pos = _track.Position + (_track.Playing ? DateTime.Now - _trackAt : TimeSpan.Zero);
            var i = lines.FindLastIndex(l => l.At <= pos);
            var current = i < 0 || lines[i].Text == "" ? "♪" : lines[i].Text;
            if (_expanded) SetLyrics(current, i + 1 < lines.Count ? lines[i + 1].Text : "");
            else if (_track.Playing && !_watch.IsRunning && !_game) compact = current;
        }
        SetCompact(compact);
    }

    string _shown = ""; double _width = 230;
    void SetCompact(string? line)
    {
        var key = line ?? "";
        if (!_expanded && DateTime.Now < _bannerUntil) return;
        if (key == _shown && _width != 0) return;
        var switched = (key == "") != (_shown == "");
        _shown = key;
        ClockRow.Visibility = line == null ? Visibility.Visible : Visibility.Collapsed;
        KaraokeRow.Visibility = line == null ? Visibility.Collapsed : Visibility.Visible;
        if (switched && _s.Animations)
            (line == null ? ClockRow : KaraokeRow).BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)));
        if (_expanded) { _width = 0; return; }
        double width = 230;
        if (line != null)
        {
            var probe = new TextBlock { Text = line, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Segoe UI Variable Text"), FontSize = FontSize };
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            width = Math.Clamp(probe.DesiredSize.Width + 80, 230, 390);
            MiniLine.Width = width - 70;
            MiniCover.Source = _track?.Cover;
            MiniLine.Text = line;
        }
        if (Math.Abs(width - _width) > 1) { _width = width; Island.BeginAnimation(WidthProperty, Anim(width)); }
    }
}
