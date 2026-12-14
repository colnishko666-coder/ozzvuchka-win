using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Ozzvuchka.Core.Models;
using Ozzvuchka.Core.Localization;

namespace Ozzvuchka.App.Views;

/// <summary>The window: a sidebar and the five pages of the app.</summary>
/// <remarks>
/// The pages are swapped through a ContentControl rather than a Frame. A Frame
/// resolves the page type through the app's XAML metadata provider, and the
/// pages here are built in code with no XAML file behind them, so there is no
/// metadata entry for them: the lookup returns nothing and WinUI faults inside
/// its own native navigation code (0xC0000005) instead of throwing. Creating the
/// page object directly has no lookup to fail, and the app needs nothing else a
/// Frame would give it — no journal, no back stack, no navigation parameters.
/// </remarks>
public sealed class MainWindow : Window
{
    private readonly NavigationView _nav = new();
    private readonly ContentControl _content = new();
    private AppLanguage _shownLanguage = AppHost.Current.Settings.Language;

    /// <summary>True once the window is live, so a selection may swap the page.</summary>
    private bool _ready;

    /// <summary>True while the menu is being rebuilt, so its own selection does not navigate twice.</summary>
    private bool _buildingMenu;

    /// <summary>The page type on screen, standing in for Frame.CurrentSourcePageType.</summary>
    private Type? _shownPage;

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
        _nav.Content = _content;
        _nav.SelectionChanged += OnSelectionChanged;

        Content = _nav;
        BuildMenu("home");

        // The first page waits until the window is live: building it earlier
        // has no XamlRoot to attach the page's resources to
        _content.Loaded += OnContentLoaded;
        Activated += OnFirstActivated;

        host.SettingsChanged += OnSettingsChanged;
        host.VoicesChanged += () => DispatcherQueue.TryEnqueue(() => BuildMenu(CurrentTag()));

        AppWindow.Resize(new Windows.Graphics.SizeInt32(1120, 780));
        TrySetIcon();
    }

    private void OnContentLoaded(object sender, RoutedEventArgs e)
    {
        _content.Loaded -= OnContentLoaded;
        NavigateFirstPage();
    }

    private void OnFirstActivated(object sender, WindowActivatedEventArgs args)
    {
        Activated -= OnFirstActivated;
        NavigateFirstPage();
    }

    /// <summary>Shows the starting page, once, when the window can take it.</summary>
    private void NavigateFirstPage()
    {
        if (_ready) return;
        // Without a XamlRoot the window is not in the tree yet; the other event will come
        if (_content.XamlRoot is null) return;
        _ready = true;
        Navigate(CurrentTag(), force: true);
    }

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (!_ready || _buildingMenu) return;
        if (args.SelectedItemContainer?.Tag is string tag) Navigate(tag);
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
        // Before the window is live the menu is relabelled only; the first
        // page is shown by NavigateFirstPage once it is activated
        if (!_ready) return;
        Navigate(tag, force: true);
    });

    private void BuildMenu(string selected)
    {
        _buildingMenu = true;
        try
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
        finally
        {
            _buildingMenu = false;
        }
    }

    /// <summary>Builds the page for a menu tag and puts it on screen.</summary>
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
        if (!force && _shownPage == page) return;

        // Created directly: a type passed to Frame would need XAML metadata
        _shownPage = page;
        _content.Content = page == typeof(VoicesPage) ? new VoicesPage()
            : page == typeof(SettingsPage) ? new SettingsPage()
            : page == typeof(LogPage) ? new LogPage()
            : page == typeof(AboutPage) ? new AboutPage()
            : new HomePage();
    }
}
