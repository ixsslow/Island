using System.IO;
using System.Text.Json;
namespace DynamicIsland.Services;

public class Todo { public string Text { get; set; } = ""; public bool Done { get; set; } }
public class Settings
{
    public double Opacity { get; set; } = 0.9;
    public double Scale { get; set; } = 1;
    public bool Monitoring { get; set; } = true;
    public bool Media { get; set; } = true;
    public bool Tasks { get; set; } = true;
    public bool Animations { get; set; } = true;
    public bool Light { get; set; }
    public bool ShowApps { get; set; } = true;
    public bool ShowShelf { get; set; } = true;
    public bool ShowTools { get; set; } = true;
    public bool Calls { get; set; } = true;
    public int LastTab { get; set; }
    public string Notes { get; set; } = "";
    public string Meetings { get; set; } = "";
    public string Accent { get; set; } = "#4C9BFF";
    public bool ShowCpu { get; set; } = true;
    public bool ShowGpu { get; set; } = true;
    public bool ShowRam { get; set; } = true;
    public bool ShowNet { get; set; } = true;
    public bool ShowDisks { get; set; } = true;
    public bool Alerts { get; set; } = true;
    public bool GameMode { get; set; }
    public bool AutoHide { get; set; } = true;
    public bool ShowLyrics { get; set; }
    public bool Extra { get; set; } = true;
    public string City { get; set; } = "";
    public string Hotkey { get; set; } = "I";
    public double? X { get; set; }
    public double? Y { get; set; }
    public List<Todo> Items { get; set; } = new();

    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIsland");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save()
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
