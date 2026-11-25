using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Summary of a deterministic Clean execution.
/// </summary>
public sealed record CleanSummary(
    IReadOnlyList<string> TrimmedProcesses,
    IReadOnlyList<string> ClosedProcesses,
    IReadOnlyList<string> SkippedProtectedProcesses);

/// <summary>
/// Deterministic PC maintenance service: trims working sets on eligible processes and
/// gracefully closes permitted clutter while respecting the Safety Whitelist.
/// </summary>
public sealed class CleanService(
    IWindowProcessService windowProcesses,
    DeckConfigurationService configuration)
{
    private static readonly HashSet<string> CriticalSystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle", "System", "Registry", "Memory Compression",
        "smss", "csrss", "wininit", "services", "lsass", "lsaiso",
        "svchost", "winlogon", "dwm", "fontdrvhost", "explorer",
        "conhost", "RuntimeBroker", "SearchHost", "StartMenuExperienceHost",
        "ShellExperienceHost", "TextInputHost", "taskhostw", "sihost",
        "ctfmon", "audiodg", "spoolsv", "WmiPrvSE", "dllhost", "ApplicationFrameHost"
    };

    public CleanSummary Execute(
        CancellationToken cancellationToken = default,
        IReadOnlySet<string>? preservedProcesses = null)
    {
        var whitelist = BuildSafetyWhitelist(configuration.Current);

        var runningProcesses = windowProcesses.GetRunningProcesses();
        var protectedPids = GetProtectedProcessIds(runningProcesses, Environment.ProcessId);
        var trimmed = new List<string>();
        var closed = new List<string>();
        var skippedProtected = new List<string>();
        var seenTrimmed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenClosed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenProtected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var process in runningProcesses)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var normalizedName = NormalizeProcessName(process.ProcessName);
            if (IsCriticalOrSelf(process, normalizedName, protectedPids))
            {
                continue;
            }

            if (whitelist.Contains(normalizedName) ||
                (preservedProcesses is not null && preservedProcesses.Contains(normalizedName)))
            {
                TryTrimAndRecord(process, normalizedName, trimmed, seenTrimmed);
                if (process.HasMainWindow)
                {
                    RecordUnique(process.ProcessName, normalizedName, skippedProtected, seenProtected);
                }

                continue;
            }

            if (process.HasMainWindow)
            {
                if (windowProcesses.CloseMainWindow(process.ProcessId))
                {
                    RecordUnique(process.ProcessName, normalizedName, closed, seenClosed);
                }

                continue;
            }

            TryTrimAndRecord(process, normalizedName, trimmed, seenTrimmed);
        }

        return new CleanSummary(trimmed, closed, skippedProtected);
    }

    /// <summary>
    /// Sends graceful close signals (<c>CloseMainWindow</c>) to all open user desktop applications,
    /// explicitly including Safety Whitelist apps, while never closing the PC Agent or critical system processes.
    /// </summary>
    public IReadOnlyList<string> CloseAllUserWindows(CancellationToken cancellationToken = default)
    {
        var runningProcesses = windowProcesses.GetRunningProcesses();
        var protectedPids = GetProtectedProcessIds(runningProcesses, Environment.ProcessId);
        var closed = new List<string>();
        var seenClosed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var process in runningProcesses)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var normalizedName = NormalizeProcessName(process.ProcessName);
            if (IsCriticalOrSelf(process, normalizedName, protectedPids) || !process.HasMainWindow)
            {
                continue;
            }

            if (windowProcesses.CloseMainWindow(process.ProcessId))
            {
                RecordUnique(process.ProcessName, normalizedName, closed, seenClosed);
            }
        }

        return closed;
    }

    private void TryTrimAndRecord(
        ProcessSnapshot process,
        string normalizedName,
        List<string> trimmed,
        HashSet<string> seenTrimmed)
    {
        if (windowProcesses.TrimWorkingSet(process.ProcessId))
        {
            RecordUnique(process.ProcessName, normalizedName, trimmed, seenTrimmed);
        }
    }

    private static void RecordUnique(
        string displayName,
        string normalizedName,
        List<string> target,
        HashSet<string> seen)
    {
        if (seen.Add(normalizedName))
        {
            target.Add(displayName);
        }
    }

    internal static HashSet<int> GetProtectedProcessIds(IReadOnlyList<ProcessSnapshot> processes, int currentProcessId)
    {
        var parentByPid = new Dictionary<int, int>();
        foreach (var process in processes)
        {
            parentByPid.TryAdd(process.ProcessId, process.ParentProcessId);
        }

        var protectedPids = new HashSet<int> { currentProcessId };
        var current = currentProcessId;
        while (parentByPid.TryGetValue(current, out var parentId) &&
               parentId > 0 &&
               protectedPids.Add(parentId))
        {
            current = parentId;
        }

        return protectedPids;
    }

    internal static bool IsAgentProcess(string normalizedName) =>
        string.Equals(normalizedName, "MobileStreamDeck.Agent", StringComparison.OrdinalIgnoreCase);

    private static bool IsCriticalOrSelf(ProcessSnapshot process, string normalizedName, IReadOnlySet<int> protectedPids) =>
        protectedPids.Contains(process.ProcessId) ||
        IsAgentProcess(normalizedName) ||
        process.ProcessId <= 4 ||
        process.SessionId == 0 ||
        CriticalSystemProcesses.Contains(normalizedName);

    internal static HashSet<string> BuildSafetyWhitelist(DeckConfiguration configuration) =>
        (configuration.SafetyWhitelist ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(NormalizeProcessName)
            .Where(name => !string.IsNullOrEmpty(name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    internal static string NormalizeProcessName(string name)
    {
        var fileName = Path.GetFileName(name.Trim());
        return fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^4]
            : fileName;
    }
}
