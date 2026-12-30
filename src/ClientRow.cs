using System.ComponentModel;
using OfirMultiRoblox.Core;

namespace OfirMultiRoblox;

/// <summary>Keeps one row per client, so refreshing its numbers doesn't replay the row's entrance.</summary>
public sealed class ClientRow(RobloxClient client) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public RobloxClient Client { get; private set; } = client;

    public void Update(RobloxClient latest)
    {
        Client = latest;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Client)));
    }
}
