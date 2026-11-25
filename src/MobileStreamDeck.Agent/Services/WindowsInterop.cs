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
/// Abstraction over Windows system operations (lock screen, power actions, memory/CPU info).
/// </summary>
public interface ISystemActions
{
    bool LockWorkStation();
    bool Sleep();
    bool Restart();
    bool Shutdown();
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
    int SessionId,
    int ParentProcessId = 0);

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

/// <summary>
/// Snapshot of the Windows default playback endpoint's master volume and mute state.
/// </summary>
public sealed record AudioVolumeState(int VolumePercent, bool IsMuted);

/// <summary>
/// Abstraction over reading and setting the Windows default playback master volume and mute state.
/// </summary>
public interface IAudioVolumeService
{
    AudioVolumeState? GetMasterVolume();
    bool TrySetMasterVolume(int levelPercent, out string? errorMessage);
    bool TryToggleMute(out AudioVolumeState? updatedVolume, out string? errorMessage);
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

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    bool ISystemActions.LockWorkStation() => OperatingSystem.IsWindows() && LockWorkStation();

    public bool Sleep() =>
        OperatingSystem.IsWindows() && SetSuspendState(hibernate: false, forceCritical: false, disableWakeEvent: false);

    public bool Restart() => RunShutdownCommand("/r /t 0");

    public bool Shutdown() => RunShutdownCommand("/s /t 0");

    private static bool RunShutdownCommand(string arguments)
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false
            });
            if (process is null)
            {
                return false;
            }

            return !process.WaitForExit(3000) || process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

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
    private const uint Th32csSnapProcess = 0x00000002;
    private static readonly nint InvalidHandleValue = -1;

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public nuint th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSizeEx(
        nint hProcess,
        nint dwMinimumWorkingSetSize,
        nint dwMaximumWorkingSetSize,
        uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32FirstW(nint hSnapshot, ref ProcessEntry32W lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32NextW(nint hSnapshot, ref ProcessEntry32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint hObject);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    public IReadOnlyList<ProcessSnapshot> GetRunningProcesses()
    {
        var parentByPid = GetParentProcessMap();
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
                        process.SessionId,
                        parentByPid.GetValueOrDefault(process.Id, 0)));
                }
                catch
                {
                    // Processes that exit or deny access during enumeration are skipped.
                }
            }
        }

        return snapshots;
    }

    private static Dictionary<int, int> GetParentProcessMap()
    {
        var map = new Dictionary<int, int>();
        if (!OperatingSystem.IsWindows())
        {
            return map;
        }

        var snapshot = InvalidHandleValue;
        try
        {
            snapshot = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
            if (snapshot == InvalidHandleValue || snapshot == nint.Zero)
            {
                return map;
            }

            var entry = new ProcessEntry32W
            {
                dwSize = (uint)Marshal.SizeOf<ProcessEntry32W>(),
                szExeFile = string.Empty
            };

            if (!Process32FirstW(snapshot, ref entry))
            {
                return map;
            }

            do
            {
                map.TryAdd((int)entry.th32ProcessID, (int)entry.th32ParentProcessID);
            }
            while (Process32NextW(snapshot, ref entry));
        }
        catch
        {
            // Fall back to empty parent map if Toolhelp32 fails.
        }
        finally
        {
            if (snapshot != InvalidHandleValue && snapshot != nint.Zero)
            {
                CloseHandle(snapshot);
            }
        }

        return map;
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
