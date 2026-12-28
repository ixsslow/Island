using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace DynamicIsland.Services;

public record IncomingCall(string Title, AutomationElement Accept, AutomationElement Decline);

// Ищет небольшое окно или уведомление, где есть сразу обе кнопки: принять и отклонить
public static class Calls
{
    static readonly HashSet<string> Apps = new(StringComparer.OrdinalIgnoreCase)
        { "ShellExperienceHost", "PhoneExperienceHost", "ms-teams", "Teams", "Discord", "Telegram", "WhatsApp", "Viber", "Zoom", "Skype" };
    static readonly Regex Yes = new(@"^(Принять|Ответить|Accept|Answer)\b", RegexOptions.IgnoreCase);
    static readonly Regex No = new(@"^(Отклонить|Сбросить|Decline|Reject)\b", RegexOptions.IgnoreCase);
    static readonly Dictionary<int, string> Names = new();

    static List<AutomationElement> All(AutomationElement window, ControlType type) =>
        window.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, type)).Cast<AutomationElement>().ToList();

    public static IncomingCall? Find()
    {
        // свойства всех окон забираются одним запросом, а не по одному
        var cache = new CacheRequest();
        cache.Add(AutomationElement.ProcessIdProperty);
        cache.Add(AutomationElement.BoundingRectangleProperty);
        AutomationElementCollection windows;
        using (cache.Activate()) windows = AutomationElement.RootElement.FindAll(TreeScope.Children, Condition.TrueCondition);
        foreach (AutomationElement window in windows)
        {
            try
            {
                var area = window.Cached.BoundingRectangle;
                if (area.IsEmpty || area.Width > 720 || area.Height > 560) continue;
                var pid = window.Cached.ProcessId;
                if (!Names.TryGetValue(pid, out var name))
                {
                    using var process = Process.GetProcessById(pid);
                    name = Names[pid] = process.ProcessName;
                }
                if (!Apps.Contains(name)) continue;
                var buttons = All(window, ControlType.Button);
                var accept = buttons.FirstOrDefault(b => Yes.IsMatch(b.Current.Name));
                var decline = buttons.FirstOrDefault(b => No.IsMatch(b.Current.Name));
                if (accept == null || decline == null) continue;
                var title = string.Join(", ", All(window, ControlType.Text).Select(t => t.Current.Name).Where(t => t != "").Take(2));
                return new IncomingCall(title == "" ? "Входящий звонок" : title, accept, decline);
            }
            catch (Exception e) when (e is ElementNotAvailableException or ArgumentException or InvalidOperationException or COMException) { }
        }
        return null;
    }
}
