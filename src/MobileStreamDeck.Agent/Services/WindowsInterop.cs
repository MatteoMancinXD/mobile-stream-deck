using System.Diagnostics;
using System.Runtime.InteropServices;
using MobileStreamDeck.Contracts;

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

/// <summary>
/// Snapshot of a running OS process observed at the <see cref="IWindowProcessService"/> boundary.
/// </summary>
public sealed record ProcessSnapshot(
    int ProcessId,
    string ProcessName,
    bool HasMainWindow,
    int SessionId);

/// <summary>
/// Abstraction over Windows process enumeration, working-set trimming, and graceful window closing.
/// </summary>
public interface IWindowProcessService
{
    IReadOnlyList<ProcessSnapshot> GetRunningProcesses();
    bool TrimWorkingSet(int processId);
    bool CloseMainWindow(int processId);
    int CloseExplorerWindows();
}

/// <summary>
/// Abstraction over Windows audio playback device enumeration and default output switching.
/// </summary>
public interface IAudioDeviceService
{
    IReadOnlyList<AudioDeviceInfo> GetPlaybackDevices();
    AudioDeviceInfo? GetDefaultPlaybackDevice();
    bool TrySetDefaultPlaybackDevice(string deviceId, out string? errorMessage);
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

public sealed class WindowsWindowProcessService : IWindowProcessService
{
    private const uint WmClose = 0x0010;

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSizeEx(
        nint hProcess,
        nint dwMinimumWorkingSetSize,
        nint dwMaximumWorkingSetSize,
        uint flags);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    public IReadOnlyList<ProcessSnapshot> GetRunningProcesses()
    {
        var snapshots = new List<ProcessSnapshot>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    snapshots.Add(new ProcessSnapshot(
                        process.Id,
                        process.ProcessName,
                        process.MainWindowHandle != nint.Zero,
                        process.SessionId));
                }
                catch
                {
                    // Processes that exit or deny access during enumeration are skipped.
                }
            }
        }

        return snapshots;
    }

    public bool TrimWorkingSet(int processId) =>
        OperatingSystem.IsWindows() &&
        TryWithProcess(processId, static process => SetProcessWorkingSetSizeEx(process.Handle, -1, -1, 0));

    public bool CloseMainWindow(int processId) =>
        TryWithProcess(processId, static process => process.CloseMainWindow());

    public int CloseExplorerWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return 0;
        }

        var closed = 0;
        var buffer = new System.Text.StringBuilder(64);
        EnumWindows((hWnd, _) =>
        {
            buffer.Clear();
            if (GetClassName(hWnd, buffer, buffer.Capacity) > 0 &&
                string.Equals(buffer.ToString(), "CabinetWClass", StringComparison.Ordinal) &&
                PostMessage(hWnd, WmClose, 0, 0))
            {
                closed++;
            }

            return true;
        }, 0);

        return closed;
    }

    private static bool TryWithProcess(int processId, Func<Process, bool> action)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return action(process);
        }
        catch
        {
            return false;
        }
    }
}
