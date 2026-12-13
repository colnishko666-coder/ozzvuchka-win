using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Ozzvuchka.App;

/// <summary>The entry point of an unpackaged WinUI 3 app.</summary>
/// <remarks>
/// A packaged app gets its Windows App SDK bootstrap from the package manifest;
/// an unpackaged one has to do it itself, which is what this class is for. The
/// rest of the app never touches it.
///
/// A failure here is invisible: nothing has drawn a window yet, so the user sees
/// only "it does not open". The exception is therefore written to a log file
/// next to the settings, which is the only way to tell what went wrong.
/// </remarks>
public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_ =>
            {
                var context = new DispatcherQueueSynchronizationContext(
                    DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                new App();
            });
        }
        catch (Exception ex)
        {
            LogStartupFailure(ex);
            throw;
        }
    }

    /// <summary>Writes why the app could not start, where the user can find it.</summary>
    private static void LogStartupFailure(Exception ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ozzvuchka");
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "startup-error.txt"),
                $"{DateTime.Now:O}{Environment.NewLine}{ex}");
        }
        catch (Exception)
        {
            // A read-only profile must not hide the original failure
        }
    }
}
