using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OfirMultiRoblox.Core;

public sealed record RobloxClient(int Id, DateTime StartedAt, long MemoryMb, bool HasWindow)
{
    public string Title => HasWindow ? $"Client {Id}" : $"Client {Id} (in the background)";

    public string Detail => $"Open {FormatUptime(DateTime.Now - StartedAt)}  ·  {MemoryMb:N0} MB";

    public static string FormatUptime(TimeSpan time) =>
        time.TotalMinutes < 1 ? "less than a minute"
        : time.TotalHours < 1 ? $"{(int)time.TotalMinutes} min"
        : $"{(int)time.TotalHours} h {time.Minutes} min";
}

public static class RobloxClients
{
    private const string ProcessName = "RobloxPlayerBeta";
    private const int CloseWaitMs = 3000;
    private const int Restore = 9;

    public static IReadOnlyList<RobloxClient> List()
    {
        var clients = new List<RobloxClient>();
        foreach (var process in Process.GetProcessesByName(ProcessName))
            using (process)
            {
                try
                {
                    clients.Add(new RobloxClient(process.Id, process.StartTime,
                        process.WorkingSet64 / (1024 * 1024), process.MainWindowHandle != IntPtr.Zero));
                }
                catch (Exception e) when (e is InvalidOperationException or Win32Exception)
                {
                    // The client closed between listing and reading it.
                }
            }
        return clients.OrderBy(c => c.StartedAt).ToList();
    }

    public static void Focus(RobloxClient client)
    {
        using var process = Find(client);
        if (process is null || process.MainWindowHandle == IntPtr.Zero) return;
        if (IsIconic(process.MainWindowHandle)) ShowWindow(process.MainWindowHandle, Restore);
        SetForegroundWindow(process.MainWindowHandle);
    }

    /// <summary>Asks the client to close, then ends it if it stays open (it can hide in the tray).</summary>
    public static async Task CloseAsync(RobloxClient client)
    {
        using var process = Find(client);
        if (process is null) return;
        if (process.CloseMainWindow())
        {
            using var timeout = new CancellationTokenSource(CloseWaitMs);
            try { await process.WaitForExitAsync(timeout.Token); return; }
            catch (OperationCanceledException) { /* still open, so end it below */ }
        }
        if (!process.HasExited) process.Kill();
    }

    // Windows reuses process ids, so the name and start time must match too.
    private static Process? Find(RobloxClient client)
    {
        try
        {
            var process = Process.GetProcessById(client.Id);
            if (process.ProcessName == ProcessName && process.StartTime == client.StartedAt) return process;
            process.Dispose();
            return null;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
}
