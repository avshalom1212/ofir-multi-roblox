using System.IO;
using OfirMultiRoblox.Core;
using Xunit;

namespace OfirMultiRoblox.Tests;

public class SingletonHoldTests
{
    // Never the real Roblox name: tests must not disturb a running client.
    private readonly string _name = "OfirTest_" + Guid.NewGuid().ToString("N");

    [Fact]
    public void Enabling_first_stops_a_client_from_creating_its_event()
    {
        using var hold = new SingletonHold(_name);
        Assert.Equal(HoldState.On, hold.TryEnable());
        Assert.Throws<WaitHandleCannotBeOpenedException>(() => new EventWaitHandle(false, EventResetMode.ManualReset, _name));
    }

    [Fact]
    public void Is_blocked_while_a_client_owns_the_name_then_recovers()
    {
        using var hold = new SingletonHold(_name);
        using (new EventWaitHandle(false, EventResetMode.ManualReset, _name))
            Assert.Equal(HoldState.Blocked, hold.TryEnable());
        Assert.Equal(HoldState.On, hold.TryEnable());
    }

    [Fact]
    public void Disabling_gives_the_name_back()
    {
        using var hold = new SingletonHold(_name);
        hold.TryEnable();
        hold.Disable();
        Assert.Equal(HoldState.Off, hold.State);
        using var client = new EventWaitHandle(false, EventResetMode.ManualReset, _name, out var created);
        Assert.True(created);
    }
}

public sealed class AccountStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "OfirTest_" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [Fact]
    public void Added_accounts_survive_a_restart_with_separate_profiles()
    {
        var store = new AccountStore(_folder);
        var main = store.Add("  Main ");
        var alt = store.Add("Alt");
        var reopened = new AccountStore(_folder);
        Assert.True(reopened.Load());
        Assert.Equal(new[] { "Main", "Alt" }, reopened.Accounts.Select(a => a.Name));
        Assert.NotEqual(store.ProfileFolder(main), store.ProfileFolder(alt));
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("main")]
    [InlineData("a name that is far too long to fit")]
    public void Rejects_empty_duplicate_and_long_names(string name)
    {
        var store = new AccountStore(_folder);
        store.Add("Main");
        Assert.Throws<ArgumentException>(() => store.Add(name));
        Assert.Single(store.Accounts);
    }

    [Fact]
    public void Removing_deletes_only_that_profile()
    {
        var store = new AccountStore(_folder);
        var main = store.Add("Main");
        var alt = store.Add("Alt");
        Directory.CreateDirectory(store.ProfileFolder(main));
        Directory.CreateDirectory(store.ProfileFolder(alt));
        store.Remove(main);
        Assert.False(Directory.Exists(store.ProfileFolder(main)));
        Assert.True(Directory.Exists(store.ProfileFolder(alt)));
        Assert.Equal(alt, Assert.Single(store.Accounts));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[null]")]
    [InlineData("[{\"Id\":\"..\\\\..\\\\x\",\"Name\":\"Bad\"}]")]
    public void Damaged_list_is_kept_as_a_copy_and_not_trusted(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "accounts.json"), content);
        var store = new AccountStore(_folder);
        Assert.False(store.Load());
        Assert.Empty(store.Accounts);
        Assert.True(File.Exists(Path.Combine(_folder, "accounts.damaged.json")));
    }

    [Fact]
    public void Refuses_a_profile_path_outside_its_folder() =>
        Assert.Throws<ArgumentException>(() => new AccountStore(_folder).ProfileFolder(new Account(@"..\..", "x")));
}

public class LauncherAndClientTests
{
    [Fact]
    public void Browser_opens_roblox_in_the_given_profile()
    {
        var start = BrowserLauncher.BuildStart("chrome.exe", @"C:\a b\profile");
        Assert.Contains(@"--user-data-dir=C:\a b\profile", start.ArgumentList);
        Assert.Equal("https://www.roblox.com/home", start.ArgumentList.Last());
    }

    [Fact]
    public void Finds_an_installed_browser() => Assert.True(File.Exists(BrowserLauncher.FindBrowser()));

    [Theory]
    [InlineData(20, "less than a minute")]
    [InlineData(300, "5 min")]
    [InlineData(5400, "1 h 30 min")]
    [InlineData(93600, "26 h 0 min")]
    public void Formats_uptime(int seconds, string expected) =>
        Assert.Equal(expected, RobloxClient.FormatUptime(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public async Task Closing_a_reused_process_id_does_nothing()
    {
        await RobloxClients.CloseAsync(new RobloxClient(Environment.ProcessId, DateTime.Now, 1, true));
        Assert.False(Environment.HasShutdownStarted);
    }
}
