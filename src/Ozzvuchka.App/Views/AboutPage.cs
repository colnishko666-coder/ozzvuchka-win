using Microsoft.UI.Xaml.Controls;
using Ozzvuchka.Core.Localization;

namespace Ozzvuchka.App.Views;

/// <summary>What the app does, and what it does with the user's screen.</summary>
public sealed class AboutPage : Page
{
    public AboutPage()
    {
        var root = new StackPanel { Spacing = 0 };
        root.Children.Add(Ui.Title(Labels.AboutTitle));
        root.Children.Add(Ui.Subtitle(Labels.Tagline));

        var (card, panel) = Ui.Card(12);
        panel.Children.Add(Ui.Body(Labels.AboutText));
        panel.Children.Add(Ui.Caption(Labels.AboutPrivacy));
        panel.Children.Add(Ui.Caption(Labels.AboutShortcuts));
        root.Children.Add(card);

        Content = Ui.Scroll(root);
    }
}
