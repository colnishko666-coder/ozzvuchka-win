using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Ozzvuchka.Core.Engine;
using Ozzvuchka.Core.Localization;

namespace Ozzvuchka.App.Views;

/// <summary>The last lines the app read, with what was said and in which voice.</summary>
public sealed class LogPage : Page
{
    private readonly AppHost _host = AppHost.Current;
    private readonly StackPanel _root = new() { Spacing = 0 };
    private readonly StackPanel _list = new() { Spacing = 2 };

    public LogPage()
    {
        Content = Ui.Scroll(_root);
        Loaded += (_, _) =>
        {
            Build();
            _host.Engine.Spoken += OnSpoken;
        };
        Unloaded += (_, _) => _host.Engine.Spoken -= OnSpoken;
    }

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title(Labels.LogTitle));
        _root.Children.Add(Ui.Subtitle(Labels.LogSubtitle));
        _root.Children.Add(Ui.Button(Labels.LogClear, Clear, "\uE74D"));

        var (card, panel) = Ui.Card(2);
        panel.Children.Add(_list);
        _root.Children.Add(card);
        Refresh();
    }

    private void Clear()
    {
        // The engine keeps the last lines; clearing here only hides them from view
        _list.Children.Clear();
        _list.Children.Add(Ui.Caption(Labels.LogEmpty));
    }

    private void Refresh()
    {
        _list.Children.Clear();
        var recent = _host.Engine.Recent;
        if (recent.Count == 0)
        {
            _list.Children.Add(Ui.Caption(Labels.LogEmpty));
            return;
        }
        foreach (var line in recent) _list.Children.Add(Row(line));
    }

    private static FrameworkElement Row(SpokenLine line)
    {
        var panel = new StackPanel { Spacing = 2, Padding = new Thickness(0, 8, 0, 8) };
        if (line.Speaker.Length > 0) panel.Children.Add(Ui.Caption(line.Speaker));
        panel.Children.Add(Ui.Mono(line.Original));
        panel.Children.Add(new TextBlock
        {
            Text = line.Spoken,
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Ui.AccentBrush,
        });
        panel.Children.Add(Ui.Caption(line.VoiceName));
        return panel;
    }

    private void OnSpoken(SpokenLine line) => DispatcherQueue.TryEnqueue(Refresh);
}
