using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Abstraction over low-level keyboard/media input so handlers can be unit-tested without OS side effects.
/// </summary>
public interface IInputSender
{
    void SendKeyTap(ushort virtualKey);
    void SendKeyCombo(IReadOnlyList<ushort> virtualKeys);
}

/// <summary>
/// Abstraction over Windows system operations (lock screen, memory/CPU info).
/// </summary>
public interface ISystemActions
{
    bool LockWorkStation();
    SystemStatsSnapshot GetStats();
}

/// <summary>
/// Abstraction over launching applications or scripts.
/// </summary>
public interface IProcessLauncher
{
    bool Start(string fileName, string? arguments = null, bool useShellExecute = true);
}

public sealed record SystemStatsSnapshot(
    string MachineName,
    double WorkingSetMb,
    int ProcessorCount,
    TimeSpan Uptime);

public sealed class WindowsInputSender : IInputSender
{
    private const uint KeyEventFKeyUp = 0x0002;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);

    public void SendKeyTap(ushort virtualKey)
    {
        keybd_event((byte)virtualKey, 0, 0, 0);
        keybd_event((byte)virtualKey, 0, KeyEventFKeyUp, 0);
    }

    public void SendKeyCombo(IReadOnlyList<ushort> virtualKeys)
    {
        foreach (var vk in virtualKeys)
        {
            keybd_event((byte)vk, 0, 0, 0);
        }

        for (var i = virtualKeys.Count - 1; i >= 0; i--)
        {
            keybd_event((byte)virtualKeys[i], 0, KeyEventFKeyUp, 0);
        }
    }
}

public sealed class WindowsSystemActions : ISystemActions
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    bool ISystemActions.LockWorkStation() => OperatingSystem.IsWindows() && LockWorkStation();

    public SystemStatsSnapshot GetStats()
    {
        using var process = Process.GetCurrentProcess();
        return new SystemStatsSnapshot(
            Environment.MachineName,
            Math.Round(process.WorkingSet64 / (1024.0 * 1024.0), 1),
            Environment.ProcessorCount,
            TimeSpan.FromMilliseconds(Environment.TickCount64));
    }
}

public sealed class DefaultProcessLauncher : IProcessLauncher
{
    public bool Start(string fileName, string? arguments = null, bool useShellExecute = true)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments ?? string.Empty,
            UseShellExecute = useShellExecute
        };

        return Process.Start(startInfo) is not null;
    }
}
