using Microsoft.UI.Xaml;
using Ozzvuchka.App.Views;

namespace Ozzvuchka.App;

/// <summary>The application object: it creates the window and keeps it alive.</summary>
public partial class App : Application
{
    private MainWindow? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppHost.Current.Start();
        _window = new MainWindow();
        _window.Activate();
    }
}
