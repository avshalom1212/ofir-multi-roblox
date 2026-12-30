using System.IO;
using System.Windows;
using OfirMultiRoblox.Core;

namespace OfirMultiRoblox;

public partial class App : Application
{
    private const string AppTitle = "Ofir Multi Roblox";
    private Mutex? _onlyCopy;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show($"Something went wrong: {args.Exception.Message}", AppTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        _onlyCopy = new Mutex(false, "OfirMultiRoblox_OnlyCopy", out var isFirst);
        if (!isFirst)
        {
            MessageBox.Show("Ofir Multi Roblox is already open.", AppTitle);
            Shutdown();
            return;
        }
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OfirMultiRoblox");
        new MainWindow(new SingletonHold(), new AccountStore(data), RobloxClients.List).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _onlyCopy?.Dispose();
        base.OnExit(e);
    }
}
