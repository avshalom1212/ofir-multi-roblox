namespace OfirMultiRoblox.Core;

public enum HoldState { Off, On, Blocked }

/// <summary>
/// Roblox allows one client by creating a named event at startup. Owning that name first, as a
/// different kind of object, stops the check from working. Roblox itself is never touched.
/// </summary>
public sealed class SingletonHold(string name = SingletonHold.RobloxName) : IDisposable
{
    public const string RobloxName = "ROBLOX_singletonEvent";
    private Mutex? _mutex;

    public HoldState State { get; private set; } = HoldState.Off;

    /// <summary>Safe to call repeatedly. Blocked means a Roblox client got the name first.</summary>
    public HoldState TryEnable()
    {
        if (_mutex is not null) return State;
        try
        {
            _mutex = new Mutex(initiallyOwned: false, name);
            State = HoldState.On;
        }
        catch (Exception e) when (e is WaitHandleCannotBeOpenedException or UnauthorizedAccessException)
        {
            State = HoldState.Blocked;
        }
        return State;
    }

    public void Disable()
    {
        _mutex?.Dispose();
        _mutex = null;
        State = HoldState.Off;
    }

    public void Dispose() => Disable();
}
