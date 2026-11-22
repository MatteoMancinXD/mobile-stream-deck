using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

public sealed class ModeTransitionTests : IDisposable
{
    private readonly string _configDirectory = Path.Combine(Path.GetTempPath(), "msd-transition-tests", Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(_configDirectory, "deck-configuration.json");

    public ModeTransitionTests()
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
    public async Task IdleToGaming_LaunchesDiscordSpotifyAndConfiguredLauncher_SwitchesAudioToGaming_AndBroadcastsState()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Gaming);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Gaming, state!.ActiveModeId);
        Assert.Equal("dev-2", audioDevices.CurrentDefaultId);
        Assert.Equal("Cuffie (HyperX Cloud 3)", state.ActiveAudioDevice?.Name);
        Assert.Equal(["discord:", "spotify:", "uplay://"], launcher.LaunchedTargets);
        Assert.Contains("close-explorer", log);
        Assert.Contains("broadcast:gaming", log);
        Assert.Single(hub.BroadcastedStates);
    }

    [Fact]
    public async Task GamingToStudio_SmartDiffKeepsSpotify_RestoresAudio_ClosesDiscordAndLauncher_AndOpensStudioDestinations()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(
            [
                new ProcessSnapshot(201, "Discord", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(202, "Spotify", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(203, "upc", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(204, "chrome", HasMainWindow: true, SessionId: 1)
            ],
            log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        log.Clear();
        launcher.LaunchedTargets.Clear();
        windowProcesses.ClosedProcessIds.Clear();
        windowProcesses.TrimmedProcessIds.Clear();

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Studio);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Studio, state!.ActiveModeId);
        Assert.Equal("dev-1", audioDevices.CurrentDefaultId);
        Assert.Equal("Autoparlanti (Echo dot)", state.ActiveAudioDevice?.Name);
        Assert.Contains(201, windowProcesses.ClosedProcessIds);
        Assert.Contains(203, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(202, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(204, windowProcesses.ClosedProcessIds);
        Assert.Equal(
            ["https://notebooklm.google.com", "https://webeep.polimi.it", "spotify:search:Lofi%20Study%202026"],
            launcher.LaunchedTargets);

        var teardownIndex = log.IndexOf("close:201");
        var explorerIndex = log.IndexOf("close-explorer");
        var audioIndex = log.IndexOf("audio:dev-1");
        var cleanTrimIndex = log.IndexOf("trim:204");
        var launchIndex = log.IndexOf("launch:https://notebooklm.google.com");
        var broadcastIndex = log.IndexOf("broadcast:studio");
        Assert.True(teardownIndex >= 0 && explorerIndex >= 0);
        Assert.True(Math.Max(teardownIndex, explorerIndex) < audioIndex);
        Assert.True(audioIndex < cleanTrimIndex);
        Assert.True(cleanTrimIndex < launchIndex);
        Assert.True(launchIndex < broadcastIndex);
    }

    [Fact]
    public async Task GamingToDev_ClosesDiscordSpotifyAndLauncher_RestoresAudio_AndOpensAntigravityAndGitHub()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(
            [
                new ProcessSnapshot(201, "Discord", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(202, "Spotify", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(203, "upc", HasMainWindow: true, SessionId: 1)
            ],
            log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        launcher.LaunchedTargets.Clear();
        windowProcesses.ClosedProcessIds.Clear();

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Dev);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Dev, state!.ActiveModeId);
        Assert.Equal("dev-1", audioDevices.CurrentDefaultId);
        Assert.Contains(201, windowProcesses.ClosedProcessIds);
        Assert.Contains(202, windowProcesses.ClosedProcessIds);
        Assert.Contains(203, windowProcesses.ClosedProcessIds);
        Assert.Equal(["antigravity", "https://github.com"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task DevToIdle_ClosesAntigravity_LeavesWhitelistedBrowserUntouched_AndReturnsToIdle()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(
            [
                new ProcessSnapshot(301, "antigravity", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(302, "chrome", HasMainWindow: true, SessionId: 1)
            ],
            log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        await service.TrySetActiveModeAsync(DeckModeIds.Dev);
        launcher.LaunchedTargets.Clear();
        windowProcesses.ClosedProcessIds.Clear();

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Idle);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Idle, state!.ActiveModeId);
        Assert.Contains(301, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(302, windowProcesses.ClosedProcessIds);
        Assert.Empty(launcher.LaunchedTargets);
        Assert.Contains("close-explorer", log);
    }

    [Fact]
    public async Task ChangingLauncherPresetWhileGamingIsActive_UpdatesConfigImmediately_AndAppliesOnNextGamingActivation()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(
            [
                new ProcessSnapshot(201, "Discord", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(202, "Spotify", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(203, "upc", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(204, "steam", HasMainWindow: true, SessionId: 1)
            ],
            log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var config = new DeckConfigurationService(ConfigPath);
        var clean = new CleanService(windowProcesses, config);
        var audioOutput = new AudioOutputService(audioDevices, config);
        var service = new DeckProfileService(config, hub, audioDevices, clean, audioOutput, launcher, windowProcesses);

        await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        Assert.Equal(["discord:", "spotify:", "uplay://"], launcher.LaunchedTargets);
        launcher.LaunchedTargets.Clear();

        var updateError = config.TryUpdate(config.Current with { SelectedGamingLauncherId = "steam" });
        Assert.Null(updateError);
        Assert.Equal("steam", config.Current.SelectedGamingLauncherId);
        Assert.Empty(launcher.LaunchedTargets);

        await service.TrySetActiveModeAsync(DeckModeIds.Idle);
        Assert.Contains(203, windowProcesses.ClosedProcessIds);

        await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        Assert.Equal(["discord:", "spotify:", "steam://open/main"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task GamingWithEpicPreset_LaunchesEpicGames_AndClosesItWhenLeavingGaming()
    {
        File.WriteAllText(ConfigPath, """{ "selectedGamingLauncherId": "epic" }""");
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(
            [
                new ProcessSnapshot(201, "Discord", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(202, "Spotify", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(205, "EpicGamesLauncher", HasMainWindow: true, SessionId: 1)
            ],
            log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        Assert.Equal(["discord:", "spotify:", "com.epicgames.launcher://"], launcher.LaunchedTargets);

        await service.TrySetActiveModeAsync(DeckModeIds.Idle);
        Assert.Contains(205, windowProcesses.ClosedProcessIds);
    }

    private DeckProfileService CreateProfileService(
        RecordingWindowProcessService windowProcesses,
        RecordingProcessLauncher launcher,
        RecordingAudioDeviceService audioDevices,
        RecordingDeckHubContext hub)
    {
        var config = new DeckConfigurationService(ConfigPath);
        var clean = new CleanService(windowProcesses, config);
        var audioOutput = new AudioOutputService(audioDevices, config);
        return new DeckProfileService(config, hub, audioDevices, clean, audioOutput, launcher, windowProcesses);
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
            return 0;
        }
    }

    private sealed class RecordingProcessLauncher(List<string> log) : IProcessLauncher
    {
        public List<string> LaunchedTargets { get; } = [];

        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true)
        {
            LaunchedTargets.Add(fileName);
            log.Add($"launch:{fileName}");
            return true;
        }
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

            public Task CommandExecuted(CommandResult result) => Task.CompletedTask;
        }
    }
}
