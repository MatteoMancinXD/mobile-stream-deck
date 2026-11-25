using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

public sealed class FullResetTests : IDisposable
{
    private readonly string _configDirectory = Path.Combine(Path.GetTempPath(), "msd-fullreset-tests", Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(_configDirectory, "deck-configuration.json");

    public FullResetTests()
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
    public async Task FullReset_GracefullyClosesNormalAndWhitelistedApps_SkipsSelfAndCritical_RestoresAudio_RunsClean_AndReturnsToIdle()
    {
        var (profileService, windowProcesses, audioDevices, hubContext, config, log) = await CreateActiveGamingSutAsync(
        [
            new ProcessSnapshot(Environment.ProcessId, "MobileStreamDeck.Agent", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(4, "System", HasMainWindow: false, SessionId: 0),
            new ProcessSnapshot(50, "dwm", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(51, "explorer", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(101, "chrome", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(102, "WINWORD", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(103, "ArtCraft", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(104, "Discord", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(105, "notepad", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(106, "bg-worker", HasMainWindow: false, SessionId: 1)
        ]);

        var dispatcher = new CommandDispatcher([new FullResetCommandHandler(profileService)]);
        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.FullReset, CommandId: "reset-1"));

        Assert.True(result.Success);
        Assert.Equal("reset-1", result.CommandId);
        Assert.Equal(ActionType.FullReset, result.Action);

        // Normal and Safety Whitelist user apps are gracefully closed via CloseMainWindow
        Assert.Contains(101, windowProcesses.ClosedProcessIds);
        Assert.Contains(102, windowProcesses.ClosedProcessIds);
        Assert.Contains(103, windowProcesses.ClosedProcessIds);
        Assert.Contains(104, windowProcesses.ClosedProcessIds);
        Assert.Contains(105, windowProcesses.ClosedProcessIds);

        // PC Agent self and critical system processes are never closed
        Assert.DoesNotContain(Environment.ProcessId, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(4, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(50, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(51, windowProcesses.ClosedProcessIds);

        // File Explorer windows closed, default audio restored, Clean ran, Deck returned to Idle & broadcast
        Assert.Contains("close-explorer", log);
        Assert.Equal("dev-1", audioDevices.CurrentDefaultId);
        Assert.Contains(106, windowProcesses.TrimmedProcessIds);

        var currentState = profileService.GetCurrentState();
        Assert.Equal(DeckModeIds.Idle, currentState.ActiveModeId);
        Assert.Equal("Altoparlanti (Echo Dot-7AW)", currentState.ActiveAudioDevice?.Name);
        Assert.Single(hubContext.BroadcastedStates);
        Assert.Equal(DeckModeIds.Idle, hubContext.BroadcastedStates[0].ActiveModeId);
    }

    [Fact]
    public async Task DeckHub_FullReset_BroadcastsCommandResultAndIdleDeckStateToAllClients()
    {
        var (profileService, _, _, hubContext, config, _) = await CreateActiveGamingSutAsync(
            [new ProcessSnapshot(101, "chrome", HasMainWindow: true, SessionId: 1)]);

        var dispatcher = new CommandDispatcher([new FullResetCommandHandler(profileService)]);
        var callerClients = new RecordingHubCallerClients();
        var deckHub = new DeckHub(dispatcher, profileService, config)
        {
            Clients = callerClients,
            Context = new FakeHubCallerContext()
        };

        var result = await deckHub.FullReset();

        Assert.True(result.Success);
        Assert.Equal(ActionType.FullReset, result.Action);
        Assert.Single(callerClients.AllClient.ExecutedCommands);
        Assert.Empty(callerClients.CallerClient.ExecutedCommands);
        Assert.Equal(ActionType.FullReset, callerClients.AllClient.ExecutedCommands[0].Action);
        Assert.Single(hubContext.BroadcastedStates);
        Assert.Equal(DeckModeIds.Idle, hubContext.BroadcastedStates[0].ActiveModeId);
    }

    [Fact]
    public async Task FullReset_NeverClosesAncestorTerminalChainHostingPcAgent()
    {
        var currentPid = Environment.ProcessId;
        var (profileService, windowProcesses, _, _, _, _) = await CreateActiveGamingSutAsync(
        [
            new ProcessSnapshot(1000, "WindowsTerminal", HasMainWindow: true, SessionId: 1, ParentProcessId: 0),
            new ProcessSnapshot(1001, "pwsh", HasMainWindow: true, SessionId: 1, ParentProcessId: 1000),
            new ProcessSnapshot(1002, "dotnet", HasMainWindow: false, SessionId: 1, ParentProcessId: 1001),
            new ProcessSnapshot(currentPid, "MobileStreamDeck.Agent", HasMainWindow: false, SessionId: 1, ParentProcessId: 1002),
            new ProcessSnapshot(2000, "chrome", HasMainWindow: true, SessionId: 1, ParentProcessId: 51),
            new ProcessSnapshot(2001, "notepad", HasMainWindow: true, SessionId: 1, ParentProcessId: 51)
        ]);

        var dispatcher = new CommandDispatcher([new FullResetCommandHandler(profileService)]);
        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.FullReset, CommandId: "reset-ancestors"));

        Assert.True(result.Success);
        Assert.Contains(2000, windowProcesses.ClosedProcessIds);
        Assert.Contains(2001, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(currentPid, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1002, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1001, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1000, windowProcesses.ClosedProcessIds);
    }

    [Fact]
    public async Task FullReset_NeverClosesAnyProcessNamedMobileStreamDeckAgent()
    {
        var otherAgentPid = Environment.ProcessId + 1000;
        var (profileService, windowProcesses, _, _, _, _) = await CreateActiveGamingSutAsync(
        [
            new ProcessSnapshot(otherAgentPid, "MobileStreamDeck.Agent", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(2002, "notepad", HasMainWindow: true, SessionId: 1)
        ]);

        var dispatcher = new CommandDispatcher([new FullResetCommandHandler(profileService)]);
        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.FullReset, CommandId: "reset-agent-name"));

        Assert.True(result.Success);
        Assert.DoesNotContain(otherAgentPid, windowProcesses.ClosedProcessIds);
        Assert.Contains(2002, windowProcesses.ClosedProcessIds);
    }

    private async Task<(
        DeckProfileService ProfileService,
        RecordingWindowProcessService WindowProcesses,
        RecordingAudioDeviceService AudioDevices,
        RecordingDeckHubContext HubContext,
        DeckConfigurationService Config,
        List<string> Log)> CreateActiveGamingSutAsync(IReadOnlyList<ProcessSnapshot> processes)
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(processes, log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: false),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: true)
            ],
            log);
        var hubContext = new RecordingDeckHubContext(log);
        var config = new DeckConfigurationService(ConfigPath);
        var clean = new CleanService(windowProcesses, config);
        var audioOutput = new AudioOutputService(audioDevices, config);
        var profileService = new DeckProfileService(config, hubContext, audioDevices, clean, audioOutput, new NoOpProcessLauncher(), windowProcesses);

        await profileService.TrySetActiveModeAsync(DeckModeIds.Gaming);
        log.Clear();
        windowProcesses.ClosedProcessIds.Clear();
        windowProcesses.TrimmedProcessIds.Clear();
        hubContext.BroadcastedStates.Clear();

        return (profileService, windowProcesses, audioDevices, hubContext, config, log);
    }

    private sealed class RecordingWindowProcessService(
        IReadOnlyList<ProcessSnapshot> processes,
        List<string> log) : IWindowProcessService
    {
        public List<int> TrimmedProcessIds { get; } = [];
        public List<int> ClosedProcessIds { get; } = [];

        public IReadOnlyList<ProcessSnapshot> GetRunningProcesses() => processes;

        public bool TrimWorkingSet(int processId)
        {
            TrimmedProcessIds.Add(processId);
            log.Add($"trim:{processId}");
            return true;
        }

        public bool CloseMainWindow(int processId)
        {
            ClosedProcessIds.Add(processId);
            log.Add($"close:{processId}");
            return true;
        }

        public int CloseExplorerWindows()
        {
            log.Add("close-explorer");
            return 2;
        }
    }

    private sealed class NoOpProcessLauncher : IProcessLauncher
    {
        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true) => true;
    }

    private sealed class RecordingAudioDeviceService(
        IReadOnlyList<AudioDeviceInfo> devices,
        List<string> log) : IAudioDeviceService
    {
        private string? _defaultId = devices.FirstOrDefault(d => d.IsDefault)?.Id ?? devices.FirstOrDefault()?.Id;

        public string? CurrentDefaultId => _defaultId;

        public IReadOnlyList<AudioDeviceInfo> GetPlaybackDevices() =>
            devices.Select(d => d with { IsDefault = string.Equals(d.Id, _defaultId, StringComparison.Ordinal) }).ToList();

        public AudioDeviceInfo? GetDefaultPlaybackDevice() =>
            GetPlaybackDevices().FirstOrDefault(d => d.IsDefault);

        public bool TrySetDefaultPlaybackDevice(string deviceId, out string? errorMessage)
        {
            if (!devices.Any(d => string.Equals(d.Id, deviceId, StringComparison.Ordinal)))
            {
                errorMessage = $"Device '{deviceId}' not found.";
                return false;
            }

            _defaultId = deviceId;
            log.Add($"audio:{deviceId}");
            errorMessage = null;
            return true;
        }
    }

    private sealed class RecordingDeckHubContext(List<string> log) : IHubContext<DeckHub, IDeckHubClient>
    {
        public List<DeckState> BroadcastedStates { get; } = [];

        public IHubClients<IDeckHubClient> Clients => new RecordingClients(this, log);
        public IGroupManager Groups => throw new NotSupportedException();

        private sealed class RecordingClients(RecordingDeckHubContext owner, List<string> log) : IHubClients<IDeckHubClient>
        {
            private readonly IDeckHubClient _client = new RecordingClient(owner, log);

            public IDeckHubClient All => _client;
            public IDeckHubClient AllExcept(IReadOnlyList<string> excludedConnectionIds) => _client;
            public IDeckHubClient Client(string connectionId) => _client;
            public IDeckHubClient Clients(IReadOnlyList<string> connectionIds) => _client;
            public IDeckHubClient Group(string groupName) => _client;
            public IDeckHubClient GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => _client;
            public IDeckHubClient Groups(IReadOnlyList<string> groupNames) => _client;
            public IDeckHubClient User(string userId) => _client;
            public IDeckHubClient Users(IReadOnlyList<string> userIds) => _client;
        }

        private sealed class RecordingClient(RecordingDeckHubContext owner, List<string> log) : IDeckHubClient
        {
            public Task DeckStateChanged(DeckState state)
            {
                owner.BroadcastedStates.Add(state);
                log.Add($"broadcast:{state.ActiveModeId}");
                return Task.CompletedTask;
            }

            public Task CommandExecuted(CommandResult result)
            {
                owner.BroadcastedCommands.Add(result);
                return Task.CompletedTask;
            }
        }

        public List<CommandResult> BroadcastedCommands { get; } = [];
    }

    private sealed class RecordingHubCallerClients : IHubCallerClients<IDeckHubClient>
    {
        public RecordingCallerClient AllClient { get; } = new();
        public RecordingCallerClient CallerClient { get; } = new();

        public IDeckHubClient All => AllClient;
        public IDeckHubClient Caller => CallerClient;
        public IDeckHubClient Others => AllClient;
        public IDeckHubClient AllExcept(IReadOnlyList<string> excludedConnectionIds) => AllClient;
        public IDeckHubClient Client(string connectionId) => AllClient;
        public IDeckHubClient Clients(IReadOnlyList<string> connectionIds) => AllClient;
        public IDeckHubClient Group(string groupName) => AllClient;
        public IDeckHubClient GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => AllClient;
        public IDeckHubClient Groups(IReadOnlyList<string> groupNames) => AllClient;
        public IDeckHubClient OthersInGroup(string groupName) => AllClient;
        public IDeckHubClient User(string userId) => AllClient;
        public IDeckHubClient Users(IReadOnlyList<string> userIds) => AllClient;

        public sealed class RecordingCallerClient : IDeckHubClient
        {
            public List<CommandResult> ExecutedCommands { get; } = [];
            public Task CommandExecuted(CommandResult result)
            {
                ExecutedCommands.Add(result);
                return Task.CompletedTask;
            }
            public Task DeckStateChanged(DeckState state) => Task.CompletedTask;
        }
    }

    private sealed class FakeHubCallerContext : HubCallerContext
    {
        public override string ConnectionId => "conn-1";
        public override string? UserIdentifier => null;
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override Microsoft.AspNetCore.Http.Features.IFeatureCollection Features { get; } = new Microsoft.AspNetCore.Http.Features.FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }
}