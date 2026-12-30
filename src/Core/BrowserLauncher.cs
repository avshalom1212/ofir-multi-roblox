using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace OfirMultiRoblox.Core;

public static class BrowserLauncher
{
    private const string HomePage = "https://www.roblox.com/home";
    private const string AppPaths = @"Software\Microsoft\Windows\CurrentVersion\App Paths\";

    public static string? FindBrowser() =>
        new[] { "chrome.exe", "msedge.exe" }
            .SelectMany(exe => new[] { Registry.CurrentUser, Registry.LocalMachine }.Select(root => ReadPath(root, exe)))
            .FirstOrDefault(File.Exists);

    public static ProcessStartInfo BuildStart(string browser, string profileFolder) =>
        new(browser)
        {
            UseShellExecute = false,
            ArgumentList = { $"--user-data-dir={profileFolder}", "--no-first-run", "--no-default-browser-check", HomePage },
        };

    public static void Open(string profileFolder)
    {
        var browser = FindBrowser() ?? throw new InvalidOperationException("Install Google Chrome or Microsoft Edge first.");
        Directory.CreateDirectory(profileFolder);
        using var process = Process.Start(BuildStart(browser, profileFolder));
    }

    private static string? ReadPath(RegistryKey root, string exe)
    {
        using var key = root.OpenSubKey(AppPaths + exe);
        return (key?.GetValue(null) as string)?.Trim('"');
    }
}
