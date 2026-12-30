using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OfirMultiRoblox.Core;
using Xunit;

namespace OfirMultiRoblox.Tests;

/// <summary>Runs the real window far off screen, so its animations play without disturbing anyone.</summary>
public class WindowRenderTests
{
    private static readonly RobloxClient Hidden = new(31196, DateTime.Now.AddMinutes(-42), 812, false);
    private static readonly RobloxClient First = new(1204, DateTime.Now.AddMinutes(-95), 1430, true);
    private static readonly RobloxClient Second = new(8812, DateTime.Now.AddSeconds(-20), 960, true);
    private static readonly RobloxClient Third = new(9120, DateTime.Now.AddMinutes(-7), 1105, true);

    [Fact]
    public void Window_shows_each_state_and_asks_before_closing()
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { RunAll(); } catch (Exception e) { failure = e; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    private static void RunAll()
    {
        // A plain Application: the real App class would run its startup and open the real window.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary { Source = new Uri("pack://application:,,,/Ofir Multi Roblox;component/Theme.xaml") };
        app.DispatcherUnhandledException += (_, e) => { Console.Error.WriteLine(e.Exception); Environment.Exit(3); };
        var folder = Path.Combine(Path.GetTempPath(), "OfirTest_" + Guid.NewGuid().ToString("N"));
        var name = "OfirTest_" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(folder);
        try
        {
            using (var roblox = new EventWaitHandle(false, EventResetMode.ManualReset, name))
            {
                var window = Open(name, folder, () => [Hidden]);
                Wait(1.6);
                Assert.Equal("Roblox got here first", Text(window, "StateTitle"));
                Assert.True(((Button)window.FindName("CloseAllButton")).IsVisible);
                Save(window, "blocked");
                window.Close();
            }

            var store = new AccountStore(folder);
            foreach (var account in new[] { "Main", "Trading alt", "Little brother" }) store.Add(account);
            IReadOnlyList<RobloxClient> clients = [First, Second, Third];
            var open = Open(name, folder, () => clients);
            Wait(0.35);
            Save(open, "rising");
            Wait(1.5);
            Assert.Equal("Multi-client is on", Text(open, "StateTitle"));
            Assert.Equal("3 clients running", Text(open, "ClientsTitle"));
            Save(open, "on");

            var cpu = Process.GetCurrentProcess().TotalProcessorTime;
            Wait(5);
            var used = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds / 5;
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "cpu.txt"), $"{used:P1} of one core");

            var answer = open.Ask("Remove Trading alt?", "This deletes its browser profile and signs it out on this PC. The Roblox account itself isn't affected.", "Remove");
            Wait(0.6);
            Save(open, "ask");
            Assert.False(open.Ask("Second question", "", "Yes").Result);
            ((Button)open.FindName("AskNo")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Wait(0.1);
            Assert.False(answer.Result);
            Assert.True(((Grid)open.FindName("Page")).IsEnabled);

            clients = [];
            Wait(3.2);
            Assert.Equal("No clients running", Text(open, "ClientsTitle"));
            Save(open, "empty");
            open.Close();
        }
        finally { Directory.Delete(folder, true); }
    }

    private static MainWindow Open(string name, string folder, Func<IReadOnlyList<RobloxClient>> clients)
    {
        var window = new MainWindow(new SingletonHold(name), new AccountStore(folder), clients)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000,
            ShowActivated = false, ShowInTaskbar = false,
        };
        window.Show();
        return window;
    }

    private static string Text(MainWindow window, string name) => ((TextBlock)window.FindName(name)).Text;

    private static void Wait(double seconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void Save(MainWindow window, string picture)
    {
        var root = (FrameworkElement)window.FindName("Root");
        var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
        using var file = File.Create(Path.Combine(AppContext.BaseDirectory, $"window-{picture}.png"));
        encoder.Save(file);
    }
}
