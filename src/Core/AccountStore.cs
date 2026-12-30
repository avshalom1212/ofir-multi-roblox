using System.IO;
using System.Text.Json;

namespace OfirMultiRoblox.Core;

/// <summary>A label and a browser profile folder. No password or login cookie is ever read.</summary>
public sealed record Account(string Id, string Name);

public sealed class AccountStore(string dataFolder)
{
    public const int MaxNameLength = 24;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private string ListPath => Path.Combine(dataFolder, "accounts.json");

    public IReadOnlyList<Account> Accounts { get; private set; } = [];

    /// <summary>Returns false if the saved list was damaged; a copy is kept beside it.</summary>
    public bool Load()
    {
        Accounts = [];
        if (!File.Exists(ListPath)) return true;
        try
        {
            var saved = JsonSerializer.Deserialize<List<Account?>>(File.ReadAllText(ListPath)) ?? [];
            if (saved.Any(a => a is null || !Guid.TryParseExact(a.Id, "N", out _) || string.IsNullOrWhiteSpace(a.Name)))
                throw new JsonException("Invalid account entry");
            Accounts = saved.Select(a => a!).ToList();
            return true;
        }
        catch (JsonException)
        {
            File.Copy(ListPath, Path.Combine(dataFolder, "accounts.damaged.json"), overwrite: true);
            return false;
        }
    }

    public Account Add(string name)
    {
        var clean = (name ?? "").Trim();
        if (clean.Length == 0) throw new ArgumentException("Type a name for the account first.");
        if (clean.Length > MaxNameLength) throw new ArgumentException($"Keep the name to {MaxNameLength} characters or fewer.");
        if (Accounts.Any(a => a.Name.Equals(clean, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"You already have an account called {clean}.");
        var account = new Account(Guid.NewGuid().ToString("N"), clean);
        Save([.. Accounts, account]);
        return account;
    }

    /// <summary>Deletes the account's browser profile too, which signs it out on this PC.</summary>
    public void Remove(Account account)
    {
        var profile = ProfileFolder(account);
        if (Directory.Exists(profile)) Directory.Delete(profile, recursive: true);
        Save(Accounts.Where(a => a.Id != account.Id).ToList());
    }

    public string ProfileFolder(Account account)
    {
        if (!Guid.TryParseExact(account.Id, "N", out _)) throw new ArgumentException("Invalid account id.");
        return Path.Combine(dataFolder, "profiles", account.Id);
    }

    private void Save(IReadOnlyList<Account> accounts)
    {
        Directory.CreateDirectory(dataFolder);
        var temp = ListPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(accounts, Json));
        File.Move(temp, ListPath, overwrite: true);
        Accounts = accounts;
    }
}
