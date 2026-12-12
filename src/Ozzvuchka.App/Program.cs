using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Ozzvuchka.App;

/// <summary>The entry point of an unpackaged WinUI 3 app.</summary>
/// <remarks>
/// A packaged app gets its Windows App SDK bootstrap from the package manifest;
/// an unpackaged one has to do it itself, which is what this class is for. The
/// rest of the app never touches it.
/// </remarks>
public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(
                DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
    }
}
