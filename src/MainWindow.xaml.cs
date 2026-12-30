using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using OfirMultiRoblox.Core;

namespace OfirMultiRoblox;

public partial class MainWindow : Window
{
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromSeconds(2);
    // A borderless window hangs this far past the screen edge when maximized.
    private const double MaximizedOverhang = 7;
    private const string MaximizeGlyph = "\uE922", RestoreGlyph = "\uE923";

    private readonly SingletonHold _hold;
    private readonly AccountStore _store;
    private readonly Func<IReadOnlyList<RobloxClient>> _listClients;
    private readonly ObservableCollection<Account> _accounts = [];
    private readonly ObservableCollection<ClientRow> _rows = [];
    private readonly DispatcherTimer _timer = new() { Interval = RefreshEvery };
    private IReadOnlyList<RobloxClient> _clients = [];
    private TaskCompletionSource<bool>? _answer;

    public MainWindow(SingletonHold hold, AccountStore store, Func<IReadOnlyList<RobloxClient>> listClients)
    {
        InitializeComponent();
        (_hold, _store, _listClients) = (hold, store, listClients);
        AccountList.ItemsSource = _accounts;
        ClientList.ItemsSource = _rows;
        HoldSwitch.IsChecked = true;
        if (!_store.Load()) ShowNotice("Your saved account list was damaged, so it starts empty. A copy was kept.");
        ShowAccounts();
        Refresh();
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => { _timer.Start(); UpdateScene(); };
        Closed += (_, _) => { _timer.Stop(); _hold.Dispose(); };
        Activated += (_, _) => UpdateScene();
        Deactivated += (_, _) => UpdateScene();
        MouseMove += (_, e) => Scene.LeanTowards(e.GetPosition(this).X / Math.Max(1, ActualWidth));
        StateChanged += (_, _) =>
        {
            var maximized = WindowState == WindowState.Maximized;
            Root.Margin = new Thickness(maximized ? MaximizedOverhang : 0);
            MaximizeButton.Content = maximized ? RestoreGlyph : MaximizeGlyph;
            UpdateScene();
        };
    }

    private void UpdateScene() => Scene.SetActivity(WindowState != WindowState.Minimized, IsActive);

    private void Refresh()
    {
        // Retrying here turns the switch on by itself once a blocking client has closed.
        if (HoldSwitch.IsChecked == true) _hold.TryEnable();
        _clients = _listClients();
        ShowState();
        ShowClients();
    }

    private void ShowState()
    {
        var (title, text) = _hold.State switch
        {
            HoldState.On => ("Multi-client is on", "Open as many accounts as you like. Keep this app open or minimised while you launch them."),
            HoldState.Blocked => ("Roblox got here first", "It's already running, maybe hidden in the tray. Close it and multi-client turns on by itself."),
            _ => ("Multi-client is off", "Roblox will only allow one client at a time."),
        };
        CloseAllButton.Visibility = _hold.State == HoldState.Blocked && _clients.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (StateTitle.Text == title) return;
        StateTitle.Text = title;
        StateText.Text = text;
        TitleShift.BeginAnimation(TranslateTransform.YProperty, Glide(18, 0, 450));
        StateTitle.BeginAnimation(OpacityProperty, Glide(0, 1, 450));
        StateText.BeginAnimation(OpacityProperty, Glide(0, 1, 700));
    }

    private void ShowClients()
    {
        ClientsTitle.Text = _clients.Count switch { 0 => "No clients running", 1 => "1 client running", var n => $"{n} clients running" };
        NoClients.Visibility = _clients.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var gone in _rows.Where(row => _clients.All(c => c.Id != row.Client.Id)).ToList()) _rows.Remove(gone);
        foreach (var client in _clients)
        {
            var row = _rows.FirstOrDefault(r => r.Client.Id == client.Id);
            if (row is null) _rows.Add(new ClientRow(client));
            else row.Update(client);
        }
        Scene.ShowClients(_clients.Select(c => c.Id), lit: _hold.State == HoldState.On);
    }

    private void ShowAccounts()
    {
        foreach (var gone in _accounts.Except(_store.Accounts).ToList()) _accounts.Remove(gone);
        foreach (var added in _store.Accounts.Except(_accounts).ToList()) _accounts.Add(added);
        NoAccounts.Visibility = _accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowNotice(string? text)
    {
        Notice.Text = text ?? "";
        Notice.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnSwitch(object sender, RoutedEventArgs e)
    {
        if (HoldSwitch.IsChecked != true) _hold.Disable();
        Refresh();
    }

    private void OnNameKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) OnAdd(sender, e);
    }

    private void OnAdd(object sender, RoutedEventArgs e) => Try(() =>
    {
        _store.Add(NameBox.Text);
        NameBox.Clear();
        ShowAccounts();
    });

    private void OnOpen(object sender, RoutedEventArgs e) => Try(() =>
    {
        BrowserLauncher.Open(_store.ProfileFolder(Item<Account>(sender)));
        Scene.Gust();
    });

    private async void OnRemove(object sender, RoutedEventArgs e)
    {
        var account = Item<Account>(sender);
        if (!await Ask($"Remove {account.Name}?", "This deletes its browser profile and signs it out on this PC. The Roblox account itself isn't affected.", "Remove")) return;
        try
        {
            _store.Remove(account);
            ShowNotice(null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShowNotice($"Close {account.Name}'s browser window, then remove it again.");
        }
        ShowAccounts();
    }

    private void OnShow(object sender, RoutedEventArgs e) => RobloxClients.Focus(Item<ClientRow>(sender).Client);

    private async void OnClose(object sender, RoutedEventArgs e)
    {
        var client = Item<ClientRow>(sender).Client;
        await CloseClients([client], $"Close client {client.Id}?", "Close it");
    }

    private async void OnCloseAll(object sender, RoutedEventArgs e) => await CloseClients(_clients, "Close all Roblox clients?", "Close all");

    private async Task CloseClients(IReadOnlyList<RobloxClient> clients, string question, string yes)
    {
        if (!await Ask(question, "You'll leave any game that's open.", yes)) return;
        try
        {
            await Task.WhenAll(clients.Select(RobloxClients.CloseAsync));
            ShowNotice(null);
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            ShowNotice("Windows couldn't close Roblox. Close it from the tray or Task Manager.");
        }
        Refresh();
    }

    /// <summary>Slides a question up from the snow and waits for the answer.</summary>
    internal async Task<bool> Ask(string title, string text, string yes)
    {
        if (_answer is not null) return false;
        var focused = Keyboard.FocusedElement;
        (AskTitle.Text, AskText.Text, AskYes.Content) = (title, text, yes);
        _answer = new TaskCompletionSource<bool>();
        Page.IsEnabled = false;
        AskLayer.Visibility = Visibility.Visible;
        AskLayer.BeginAnimation(OpacityProperty, Glide(0, 1, 180));
        AskShift.BeginAnimation(TranslateTransform.YProperty, Glide(140, 0, 380));
        AskNo.Focus();
        var agreed = await _answer.Task;
        _answer = null;
        AskLayer.Visibility = Visibility.Collapsed;
        Page.IsEnabled = true;
        focused?.Focus();
        return agreed;
    }

    private void OnAskYes(object sender, RoutedEventArgs e) => _answer?.TrySetResult(true);
    private void OnAskNo(object sender, RoutedEventArgs e) => _answer?.TrySetResult(false);
    private void OnQuit(object sender, RoutedEventArgs e) => Close();
    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Try(Action action)
    {
        try
        {
            action();
            ShowNotice(null);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException
                                          or UnauthorizedAccessException or Win32Exception)
        {
            ShowNotice(error.Message);
        }
    }

    private static DoubleAnimation Glide(double from, double to, int milliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? milliseconds : 0))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };

    private static T Item<T>(object sender) => (T)((FrameworkElement)sender).DataContext;
}
