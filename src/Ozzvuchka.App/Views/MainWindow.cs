using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Ozzvuchka.Core.Models;
using Ozzvuchka.Core.Localization;

namespace Ozzvuchka.App.Views;

/// <summary>The window: a sidebar and the five pages of the app.</summary>
public sealed class MainWindow : Window
{
    private readonly NavigationView _nav = new();
    private readonly Frame _frame = new();
    private AppLanguage _shownLanguage = AppHost.Current.Settings.Language;

    public MainWindow()
    {
        Title = Labels.AppName;
        var host = AppHost.Current;
        host.Dispatcher = DispatcherQueue;

        _nav.PaneDisplayMode = NavigationViewPaneDisplayMode.Left;
        _nav.IsSettingsVisible = false;
        _nav.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
        _nav.OpenPaneLength = 220;
        _nav.CompactPaneLength = 48;
        _nav.IsPaneOpen = true;
        _nav.Content = _frame;
        _nav.SelectionChanged += (_, args) =>
        {
            if (args.SelectedItemContainer?.Tag is string tag) Navigate(tag);
        };

        Content = _nav;
        BuildMenu("home");
        Navigate("home");
        host.SettingsChanged += OnSettingsChanged;
        host.VoicesChanged += () => DispatcherQueue.TryEnqueue(() => BuildMenu(CurrentTag()));

        AppWindow.Resize(new Windows.Graphics.SizeInt32(1120, 780));
        TrySetIcon();
    }

    private void TrySetIcon()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Ozzvuchka.ico");
            if (File.Exists(path)) AppWindow.SetIcon(path);
        }
        catch (Exception)
        {
            // The icon is decoration; failing to load it must not stop the app
        }
    }

    private string CurrentTag() => (_nav.SelectedItem as NavigationViewItem)?.Tag as string ?? "home";

    /// <summary>Rebuilds the pages only when the interface language changed.</summary>
    /// <remarks>
    /// Every other setting is applied in place: rebuilding the page on each one
    /// would reset the slider the user is dragging and lose the keyboard focus.
    /// </remarks>
    private void OnSettingsChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        var language = AppHost.Current.Settings.Language;
        if (language == _shownLanguage) return;
        _shownLanguage = language;
        var tag = CurrentTag();
        BuildMenu(tag);
        Navigate(tag, force: true);
    });

    private void BuildMenu(string selected)
    {
        _nav.MenuItems.Clear();

        void Add(string tag, string text, string glyph) => _nav.MenuItems.Add(new NavigationViewItem
        {
            Content = text,
            Tag = tag,
            Icon = new FontIcon { Glyph = glyph },
        });

        Add("home", Labels.NavHome, "\uE7F4");
        Add("voices", Labels.NavVoices, "\uE720");
        Add("settings", Labels.NavSettings, "\uE713");
        Add("log", Labels.NavLog, "\uE9D9");
        Add("about", Labels.NavAbout, "\uE946");

        foreach (var item in _nav.MenuItems.OfType<NavigationViewItem>())
        {
            if ((string?)item.Tag == selected)
            {
                _nav.SelectedItem = item;
                break;
            }
        }
    }

    private void Navigate(string tag, bool force = false)
    {
        var page = tag switch
        {
            "voices" => typeof(VoicesPage),
            "settings" => typeof(SettingsPage),
            "log" => typeof(LogPage),
            "about" => typeof(AboutPage),
            _ => typeof(HomePage),
        };
        if (force || _frame.CurrentSourcePageType != page)
        {
            _frame.Navigate(page);
        }
    }
}
