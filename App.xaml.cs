using System.IO;
using System.Windows;
namespace DynamicIsland;

public partial class App : Application
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIsland");
    Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        // второй запуск не нужен: два островка мешали бы друг другу
        _single = new Mutex(true, "DynamicIsland.SingleInstance", out var first);
        if (!first) Environment.Exit(0);
        DispatcherUnhandledException += (_, a) => { Log(a.Exception); a.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Log(a.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, a) => Log(a.Exception);
        base.OnStartup(e);
    }

    public static void Log(object error)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var file = Path.Combine(Folder, "log.txt");
            if (File.Exists(file) && new FileInfo(file).Length > 500_000) File.Delete(file);
            File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {error}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
