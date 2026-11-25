using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

public sealed class CleanEngineTests : IDisposable
{
    private readonly string _configDirectory = Path.Combine(Path.GetTempPath(), "msd-clean-tests", Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(_configDirectory, "deck-configuration.json");

    public CleanEngineTests()
    {
        Directory.CreateDirectory(_configDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_configDirectory))
        {
            Directory.Delete(_configDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Clean_TrimsWorkingSetsOnEligibleBackgroundProcesses_AndReportsSummary()
    {
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(101, "bgworker", HasMainWindow: false, SessionId: 1)
        ]);
        var config = new DeckConfigurationService(ConfigPath);
        var dispatcher = new CommandDispatcher([new CleanCommandHandler(new CleanService(windowProcesses, config))]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.Clean));

        Assert.True(result.Success);
        Assert.Equal(ActionType.Clean, result.Action);
        Assert.Equal([101], windowProcesses.TrimmedProcessIds);
        Assert.Empty(windowProcesses.ClosedProcessIds);
        Assert.NotNull(result.Data);
        var trimmed = Assert.IsAssignableFrom<IEnumerable<string>>(result.Data!["trimmedProcesses"]);
        Assert.Equal(["bgworker"], trimmed);
    }

    [Fact]
    public async Task Clean_GracefullyClosesNonWhitelistedWindowedClutter_AndSkipsSafetyWhitelist()
    {
        File.WriteAllText(ConfigPath, """
            {
              "pairingToken": "test-token",
              "safetyWhitelist": ["C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe", "WINWORD", "ArtCraft", "Code", null]
            }
            """);

        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(101, "notepad", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(102, "chrome", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(103, "WINWORD", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(104, "ArtCraft", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(105, "code", HasMainWindow: true, SessionId: 1)
        ]);
        var config = new DeckConfigurationService(ConfigPath);
        var dispatcher = new CommandDispatcher([new CleanCommandHandler(new CleanService(windowProcesses, config))]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.Clean));

        Assert.True(result.Success);
        Assert.Equal([101], windowProcesses.ClosedProcessIds);
        Assert.Equal([102, 103, 104, 105], windowProcesses.TrimmedProcessIds);
        Assert.Equal(["notepad"], Assert.IsAssignableFrom<IEnumerable<string>>(result.Data!["closedProcesses"]));
        Assert.Equal(
            ["chrome", "WINWORD", "ArtCraft", "code"],
            Assert.IsAssignableFrom<IEnumerable<string>>(result.Data!["skippedProtectedProcesses"]));
    }

    [Fact]
    public async Task Clean_NeverClosesOrTrimsCriticalSystemProcessesOrPcAgent()
    {
        var currentPid = Environment.ProcessId;
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(currentPid, "MobileStreamDeck.Agent", HasMainWindow: false, SessionId: 1),
            new ProcessSnapshot(4, "System", HasMainWindow: false, SessionId: 0),
            new ProcessSnapshot(500, "svchost", HasMainWindow: false, SessionId: 0),
            new ProcessSnapshot(600, "dwm", HasMainWindow: false, SessionId: 1),
            new ProcessSnapshot(700, "explorer", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(800, "notepad", HasMainWindow: true, SessionId: 1)
        ]);
        var config = new DeckConfigurationService(ConfigPath);
        var dispatcher = new CommandDispatcher([new CleanCommandHandler(new CleanService(windowProcesses, config))]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.Clean));

        Assert.True(result.Success);
        Assert.Empty(windowProcesses.TrimmedProcessIds);
        Assert.Equal([800], windowProcesses.ClosedProcessIds);
    }

    [Fact]
    public async Task Clean_UsesBuiltInDefaultSafetyWhitelist_AndDeduplicatesProtectedWindowApps()
    {
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(201, "chrome", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(202, "chrome", HasMainWindow: false, SessionId: 1),
            new ProcessSnapshot(203, "msedge", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(204, "firefox", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(205, "brave", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(206, "opera", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(207, "WINWORD", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(208, "EXCEL", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(209, "POWERPNT", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(210, "ONENOTE", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(211, "ArtCraft", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(212, "bgworker", HasMainWindow: false, SessionId: 1)
        ]);
        var config = new DeckConfigurationService(ConfigPath);
        var dispatcher = new CommandDispatcher([new CleanCommandHandler(new CleanService(windowProcesses, config))]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.Clean));

        Assert.True(result.Success);
        Assert.Equal([201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212], windowProcesses.TrimmedProcessIds);
        Assert.Empty(windowProcesses.ClosedProcessIds);
        Assert.Equal(
            ["chrome", "msedge", "firefox", "brave", "opera", "WINWORD", "EXCEL", "POWERPNT", "ONENOTE", "ArtCraft"],
            Assert.IsAssignableFrom<IEnumerable<string>>(result.Data!["skippedProtectedProcesses"]));
    }

    [Fact]
    public async Task Clean_NeverClosesOrTrimsAncestorTerminalChainHostingPcAgent()
    {
        var currentPid = Environment.ProcessId;
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(1000, "WindowsTerminal", HasMainWindow: true, SessionId: 1, ParentProcessId: 0),
            new ProcessSnapshot(1001, "powershell", HasMainWindow: true, SessionId: 1, ParentProcessId: 1000),
            new ProcessSnapshot(1002, "dotnet", HasMainWindow: false, SessionId: 1, ParentProcessId: 1001),
            new ProcessSnapshot(currentPid, "MobileStreamDeck.Agent", HasMainWindow: false, SessionId: 1, ParentProcessId: 1002),
            new ProcessSnapshot(2000, "notepad", HasMainWindow: true, SessionId: 1, ParentProcessId: 51),
            new ProcessSnapshot(2001, "cmd", HasMainWindow: true, SessionId: 1, ParentProcessId: 51)
        ]);
        var config = new DeckConfigurationService(ConfigPath);
        var dispatcher = new CommandDispatcher([new CleanCommandHandler(new CleanService(windowProcesses, config))]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.Clean));

        Assert.True(result.Success);
        Assert.DoesNotContain(currentPid, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1002, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1001, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1000, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(currentPid, windowProcesses.TrimmedProcessIds);
        Assert.DoesNotContain(1002, windowProcesses.TrimmedProcessIds);
        Assert.DoesNotContain(1001, windowProcesses.TrimmedProcessIds);
        Assert.DoesNotContain(1000, windowProcesses.TrimmedProcessIds);
        Assert.Contains(2000, windowProcesses.ClosedProcessIds);
        Assert.Contains(2001, windowProcesses.ClosedProcessIds);
    }

    [Fact]
    public async Task Clean_NeverClosesOrTrimsAnyProcessNamedMobileStreamDeckAgent()
    {
        var otherAgentPid = Environment.ProcessId + 1000;
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(otherAgentPid, "MobileStreamDeck.Agent", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(2002, "notepad", HasMainWindow: true, SessionId: 1)
        ]);
        var config = new DeckConfigurationService(ConfigPath);
        var dispatcher = new CommandDispatcher([new CleanCommandHandler(new CleanService(windowProcesses, config))]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.Clean));

        Assert.True(result.Success);
        Assert.DoesNotContain(otherAgentPid, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(otherAgentPid, windowProcesses.TrimmedProcessIds);
        Assert.Equal([2002], windowProcesses.ClosedProcessIds);
    }

    private sealed class FakeWindowProcessService(IReadOnlyList<ProcessSnapshot> processes) : IWindowProcessService
    {
        public List<int> TrimmedProcessIds { get; } = [];
        public List<int> ClosedProcessIds { get; } = [];

        public IReadOnlyList<ProcessSnapshot> GetRunningProcesses() => processes;

        public bool TrimWorkingSet(int processId)
        {
            TrimmedProcessIds.Add(processId);
            return true;
        }

        public bool CloseMainWindow(int processId)
        {
            ClosedProcessIds.Add(processId);
            return true;
        }

        public int CloseExplorerWindows() => 0;
    }
}
