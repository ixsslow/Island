using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using DynamicIsland.Services;
namespace DynamicIsland;

public partial class MainWindow
{
    readonly DispatcherTimer _callTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    IncomingCall? _call; bool _scanning;

    void InitCalls()
    {
        _callTimer.Tick += async (_, _) =>
        {
            if (_scanning) return;
            _scanning = true;
            try { ShowCall(await Task.Run(() => Calls.Find())); }
            catch (Exception) { ShowCall(null); } // служба доступности временно не отвечает
            finally { _scanning = false; }
        };
        _callTimer.IsEnabled = _s.Calls;
        // пока компьютер заблокирован, опросы не нужны
        Microsoft.Win32.SystemEvents.SessionSwitch += (_, e) => Dispatcher.BeginInvoke(() =>
        {
            if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) { _timer.Stop(); _live.Stop(); _callTimer.Stop(); _lyricsTimer.Stop(); }
            else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) { _timer.Start(); _live.Start(); _callTimer.IsEnabled = _s.Calls; }
        });
    }
    void ShowCall(IncomingCall? call)
    {
        var was = _call != null;
        _call = call;
        if (call != null) CallName.Text = call.Title;
        if (was == (call != null)) return;
        CallRow.Visibility = call != null ? Visibility.Visible : Visibility.Collapsed;
        Island.MinWidth = call != null ? 370 : 0;
        if (!_expanded) Height = call != null ? 160 : 110;
        if (call != null) Island.Visibility = Visibility.Visible;
    }
    void Accept_Click(object s, RoutedEventArgs e) => Press(_call?.Accept);
    void Decline_Click(object s, RoutedEventArgs e) => Press(_call?.Decline);
    void Press(AutomationElement? button)
    {
        if (button == null) return;
        try { ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); ShowCall(null); }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException)
        { CallName.Text = "Ответьте в самом приложении"; }
    }
}
