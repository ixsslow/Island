using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
namespace DynamicIsland.Services;

public record Track(string Title, string Artist, bool Playing, double Progress, BitmapImage? Cover, TimeSpan Position, TimeSpan Duration);

// Системное управление мультимедиа Windows: Spotify, браузеры, плееры
public sealed class MediaService
{
    GlobalSystemMediaTransportControlsSessionManager? _manager;
    string? _coverKey; BitmapImage? _cover;
    GlobalSystemMediaTransportControlsSession? Session => _manager?.GetCurrentSession();

    public async Task<Track?> GetAsync()
    {
        _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var s = Session;
        if (s is null) return null;
        var p = await s.TryGetMediaPropertiesAsync();
        bool playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        var t = s.GetTimelineProperties();
        var pos = t.Position + (playing && t.LastUpdatedTime.Year > 2000 ? DateTimeOffset.Now - t.LastUpdatedTime : TimeSpan.Zero);
        double progress = t.EndTime > TimeSpan.Zero ? Math.Clamp(pos / t.EndTime, 0, 1) : 0;
        var key = p.Title + p.Artist;
        if (key != _coverKey || _cover is null)
        {
            _coverKey = key; _cover = null;
            if (p.Thumbnail is not null)
            {
                using var src = (await p.Thumbnail.OpenReadAsync()).AsStreamForRead();
                var ms = new MemoryStream(); await src.CopyToAsync(ms); ms.Position = 0;
                var img = new BitmapImage();
                img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.DecodePixelWidth = 104; img.StreamSource = ms; img.EndInit();
                _cover = img;
            }
        }
        return new Track(p.Title, p.Artist, playing, progress, _cover, pos, t.EndTime);
    }

    public async Task PreviousAsync() { if (Session is { } s) await s.TrySkipPreviousAsync(); }
    public async Task ToggleAsync() { if (Session is { } s) await s.TryTogglePlayPauseAsync(); }
    public async Task NextAsync() { if (Session is { } s) await s.TrySkipNextAsync(); }
}
