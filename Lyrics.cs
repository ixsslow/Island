using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace DynamicIsland.Services;

public record LyricLine(TimeSpan At, string Text);
public record LyricsResult(List<LyricLine> Synced, string Plain);

// Тексты из открытой базы LRCLIB; на диск не сохраняются
public static class Lyrics
{
    static readonly HttpClient Http = Create();
    static HttpClient Create()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("DynamicIsland/1.0");
        return h;
    }
    public static async Task<LyricsResult> FindAsync(string title, string artist, double seconds)
    {
        var clean = Regex.Replace(title, @"\s*[\(\[].*?[\)\]]", "").Trim();
        return await SearchAsync($"track_name={Uri.EscapeDataString(clean)}&artist_name={Uri.EscapeDataString(artist)}", seconds)
            ?? await SearchAsync($"q={Uri.EscapeDataString(clean)}", seconds)
            ?? new LyricsResult(new(), "");
    }
    static async Task<LyricsResult?> SearchAsync(string query, double seconds)
    {
        using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://lrclib.net/api/search?" + query));
        static string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static double D(JsonElement e) => e.TryGetProperty("duration", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
        var best = doc.RootElement.EnumerateArray()
            .Where(e => (seconds <= 0 || Math.Abs(D(e) - seconds) < 5) && S(e, "plainLyrics") + S(e, "syncedLyrics") != "")
            .OrderByDescending(e => S(e, "syncedLyrics") != "")
            .FirstOrDefault();
        if (best.ValueKind != JsonValueKind.Object) return null;
        var lines = Regex.Matches(S(best, "syncedLyrics"), @"^\[(\d+):(\d+(?:\.\d+)?)\](.*)$", RegexOptions.Multiline)
            .Select(m => new LyricLine(TimeSpan.FromSeconds(int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)), m.Groups[3].Value.Trim()))
            .ToList();
        return new LyricsResult(lines, S(best, "plainLyrics"));
    }
}
