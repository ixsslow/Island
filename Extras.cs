using System.IO;
using System.Net.Http;
using System.Text.Json;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;
namespace DynamicIsland.Services;

public record Weather(double Temp, double Wind, int Code, bool Day, string City);

public sealed class Extras
{
    public Weather? Current { get; private set; }
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    string _city = "", _weather = ""; DateTime _at;

    public async Task<string> WeatherAsync(string city)
    {
        if (city == "") { Current = null; return "Укажите город в настройках"; }
        if (city == _city && DateTime.Now - _at < TimeSpan.FromMinutes(15)) return _weather;
        _city = city; _at = DateTime.Now; _weather = "Погода загружается…"; Current = null;
        try
        {
            using var g = JsonDocument.Parse(await Http.GetStringAsync($"https://geocoding-api.open-meteo.com/v1/search?count=1&language=ru&name={Uri.EscapeDataString(city)}"));
            if (!g.RootElement.TryGetProperty("results", out var r)) return _weather = "Погода: город не найден";
            var lat = r[0].GetProperty("latitude").GetRawText();
            var lon = r[0].GetProperty("longitude").GetRawText();
            using var w = JsonDocument.Parse(await Http.GetStringAsync($"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,wind_speed_10m,weather_code,is_day&wind_speed_unit=ms"));
            var c = w.RootElement.GetProperty("current");
            Current = new Weather(c.GetProperty("temperature_2m").GetDouble(), c.GetProperty("wind_speed_10m").GetDouble(),
                c.GetProperty("weather_code").GetInt32(), c.GetProperty("is_day").GetInt32() == 1, city);
            return _weather = $"{city}: {c.GetProperty("temperature_2m").GetDouble():0}°C, ветер {c.GetProperty("wind_speed_10m").GetDouble():0} м/с (Open-Meteo)";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            _at = DateTime.Now.AddMinutes(-14);
            return _weather = "Погода недоступна";
        }
    }

    public static async Task<string> DevicesAsync()
    {
        var lines = new List<string>();
        try
        {
            var id = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
            if (id != "") lines.Add("Вывод: " + (await DeviceInformation.CreateFromIdAsync(id)).Name);
            var bt = await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
            if (bt.Count > 0) lines.Add("Bluetooth: " + string.Join(", ", bt.Select(d => d.Name)));
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady))
                lines.Add($"USB: {d.Name} {d.VolumeLabel}");
            var dir = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            if (dir.Exists)
                foreach (var f in dir.EnumerateFiles().Where(f => f.Extension is ".crdownload" or ".part" or ".partial"))
                    lines.Add($"Загрузка: {f.Name} ({f.Length / 1048576.0:0.0} МБ)");
        }
        catch (Exception e) { lines.Add("Часть данных об устройствах недоступна: " + e.Message); }
        return string.Join("\n", lines);
    }
}
