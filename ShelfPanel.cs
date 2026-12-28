using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace DynamicIsland;

public class ShelfPanel : StackPanel
{
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    readonly List<string> _files = new(), _clips = new();
    readonly StackPanel _fileList = new(), _clipList = new();
    static readonly Brush Soft = new SolidColorBrush(Color.FromArgb(34, 128, 128, 128));
    uint _seen = GetClipboardSequenceNumber();

    public ShelfPanel()
    {
        AllowDrop = true; Background = Brushes.Transparent; Margin = new Thickness(0, 4, 0, 12);
        Children.Add(new Border { Background = Soft, CornerRadius = new CornerRadius(16), Padding = new Thickness(14),
            Child = new TextBlock { Text = "Перетащите сюда файлы", TextAlignment = TextAlignment.Center } });
        Children.Add(_fileList);
        Children.Add(new TextBlock { Text = "Буфер обмена (текст, только до выхода)", FontSize = 11, Opacity = 0.65, Margin = new Thickness(6, 8, 0, 2) });
        Children.Add(_clipList);
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] dropped) return;
            foreach (var file in dropped) if (!_files.Contains(file)) _files.Add(file);
            Render();
        };
        MouseLeftButtonDown += (_, e) => e.Handled = true;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => ReadClipboard();
        timer.Start();
    }

    void ReadClipboard()
    {
        var number = GetClipboardSequenceNumber();
        if (number == _seen) return;
        try
        {
            // менеджеры паролей помечают секреты: такие записи не берём
            if (!Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing") && Clipboard.ContainsText())
            {
                var text = Clipboard.GetText();
                if (text.Length is > 0 and < 100_000)
                {
                    _clips.Remove(text); _clips.Insert(0, text);
                    if (_clips.Count > 6) _clips.RemoveAt(6);
                    Render();
                }
            }
            _seen = number;
        }
        catch (ExternalException) { } // буфер занят, повторим через секунду
    }

    void Render()
    {
        _fileList.Children.Clear(); _clipList.Children.Clear();
        foreach (var file in _files)
        {
            var label = Row(_fileList, Path.GetFileName(file), () => _files.Remove(file));
            label.ToolTip = "Перетащите в другое окно";
            label.MouseMove += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                    DragDrop.DoDragDrop(label, new DataObject(DataFormats.FileDrop, new[] { file }), DragDropEffects.Copy);
            };
        }
        foreach (var clip in _clips)
        {
            var label = Row(_clipList, clip.ReplaceLineEndings(" ").Trim(), () => _clips.Remove(clip));
            label.ToolTip = "Скопировать снова";
            label.MouseLeftButtonDown += (_, e) => { e.Handled = true; try { Clipboard.SetText(clip); } catch (ExternalException) { } };
        }
    }

    Border Row(StackPanel list, string text, Action remove)
    {
        var close = new Button { Content = "✕" };
        close.SetResourceReference(StyleProperty, "Text");
        close.Click += (_, _) => { remove(); Render(); };
        DockPanel.SetDock(close, Dock.Right);
        var label = new Border { Background = Soft, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 6, 10, 6), Cursor = Cursors.Hand,
            Child = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis } };
        list.Children.Add(new DockPanel { Margin = new Thickness(0, 2, 0, 2), Children = { close, label } });
        return label;
    }
}
