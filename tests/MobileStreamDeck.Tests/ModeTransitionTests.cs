using System.ComponentModel;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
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
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Gaming);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Gaming, state!.ActiveModeId);
        Assert.Equal("dev-2", audioDevices.CurrentDefaultId);
        Assert.Equal("Cuffie (HyperX Cloud III)", state.ActiveAudioDevice?.Name);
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
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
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
        Assert.Equal("Altoparlanti (Echo Dot-7AW)", state.ActiveAudioDevice?.Name);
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
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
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
        Assert.Equal(["antigravity", "Antigravity IDE", "https://github.com"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task IdleToDev_ResolvesLocalAntigravityInstallation_WhenPresent()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService([], log);
        var hub = new RecordingDeckHubContext(log);
        var expectedExe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Antigravity",
            "Antigravity.exe");
        var service = CreateProfileService(
            windowProcesses,
            launcher,
            audioDevices,
            hub,
            fileExists: path => string.Equals(path, expectedExe, StringComparison.OrdinalIgnoreCase));

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Dev);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Dev, state!.ActiveModeId);
        Assert.Equal([expectedExe, "Antigravity IDE", "https://github.com"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task IdleToDev_UsesExplicitConfiguredAntigravityPath_WhenCustomized()
    {
        const string customPath = @"D:\Tools\Antigravity\Antigravity.exe";
        var config = new DeckConfigurationService(ConfigPath);
        var devMode = config.Current.Modes.Single(m => m.Id == DeckModeIds.Dev);
        var updatedModes = config.Current.Modes
            .Select(m => m.Id == DeckModeIds.Dev ? devMode with { Apps = [customPath] } : m)
            .ToList();
        Assert.Null(config.TryUpdate(config.Current with { Modes = updatedModes }));

        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService([], log);
        var hub = new RecordingDeckHubContext(log);
        var clean = new CleanService(windowProcesses, config);
        var audioOutput = new AudioOutputService(audioDevices, config);
        var service = new DeckProfileService(
            config,
            hub,
            audioDevices,
            clean,
            audioOutput,
            launcher,
            windowProcesses,
            fileExists: _ => true);

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Dev);

        Assert.NotNull(state);
        Assert.Equal([customPath, "https://github.com"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task DevTransition_WhenAntigravityThrows_LogsError_StillOpensGitHub_UpdatesMode_AndBroadcastsState()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(
            log,
            onStart: target =>
            {
                if (string.Equals(target, "antigravity", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Win32Exception("The system cannot find the file specified.");
                }

                return true;
            });
        var audioDevices = new RecordingAudioDeviceService([], log);
        var hub = new RecordingDeckHubContext(log);
        var logger = new RecordingLogger<DeckProfileService>();
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub, logger: logger);

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Dev);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Dev, state!.ActiveModeId);
        Assert.Equal(["Antigravity IDE", "https://github.com"], launcher.LaunchedTargets);
        Assert.Single(hub.BroadcastedStates);
        Assert.Equal(DeckModeIds.Dev, hub.BroadcastedStates[0].ActiveModeId);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("antigravity", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GamingAndStudioTransitions_WhenUrlSpotifyOrLauncherFails_ContinueRemainingLaunches_AndBroadcastState()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(
            log,
            onStart: target => target switch
            {
                "uplay://" => false,
                "https://notebooklm.google.com" => throw new InvalidOperationException("Browser failed"),
                "spotify:search:Lofi%20Study%202026" => throw new InvalidOperationException("Spotify URI failed"),
                _ => true
            });
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var logger = new RecordingLogger<DeckProfileService>();
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub, logger: logger);

        var gamingState = await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        Assert.NotNull(gamingState);
        Assert.Equal(DeckModeIds.Gaming, gamingState!.ActiveModeId);
        Assert.Equal(["discord:", "spotify:"], launcher.LaunchedTargets);

        launcher.LaunchedTargets.Clear();
        var studioState = await service.TrySetActiveModeAsync(DeckModeIds.Studio);
        Assert.NotNull(studioState);
        Assert.Equal(DeckModeIds.Studio, studioState!.ActiveModeId);
        Assert.Equal(["https://webeep.polimi.it"], launcher.LaunchedTargets);
        Assert.Equal(2, hub.BroadcastedStates.Count);
        Assert.True(logger.Entries.Count >= 3);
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
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true)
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
    public async Task IdleToDev_ResolvesBothAntigravityAndAntigravityIde_WhenPresent()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService([], log);
        var hub = new RecordingDeckHubContext(log);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var expectedStandardExe = Path.Combine(localAppData, "Programs", "Antigravity", "Antigravity.exe");
        var expectedIdeExe = Path.Combine(localAppData, "Programs", "Antigravity IDE", "Antigravity IDE.exe");
        var service = CreateProfileService(
            windowProcesses,
            launcher,
            audioDevices,
            hub,
            fileExists: path =>
                string.Equals(path, expectedStandardExe, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, expectedIdeExe, StringComparison.OrdinalIgnoreCase));

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Dev);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Dev, state!.ActiveModeId);
        Assert.Equal([expectedStandardExe, expectedIdeExe, "https://github.com"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task DevToIdle_ClosesBothAntigravityAndAntigravityIde_LeavesWhitelistedBrowserUntouched()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(
            [
                new ProcessSnapshot(301, "antigravity", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(302, "Antigravity IDE", HasMainWindow: true, SessionId: 1),
                new ProcessSnapshot(303, "chrome", HasMainWindow: true, SessionId: 1)
            ],
            log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService([], log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        await service.TrySetActiveModeAsync(DeckModeIds.Dev);
        windowProcesses.ClosedProcessIds.Clear();

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Idle);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Idle, state!.ActiveModeId);
        Assert.Contains(301, windowProcesses.ClosedProcessIds);
        Assert.Contains(302, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(303, windowProcesses.ClosedProcessIds);
    }

    [Fact]
    public async Task DevTransition_WhenOneAntigravityThrows_StillLaunchesSecondAndGitHub_AndBroadcastsState()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(
            log,
            onStart: target =>
            {
                if (string.Equals(target, "antigravity", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Win32Exception("The system cannot find the file specified.");
                }

                return true;
            });
        var audioDevices = new RecordingAudioDeviceService([], log);
        var hub = new RecordingDeckHubContext(log);
        var logger = new RecordingLogger<DeckProfileService>();
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub, logger: logger);

        var state = await service.TrySetActiveModeAsync(DeckModeIds.Dev);

        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Dev, state!.ActiveModeId);
        Assert.Equal(["Antigravity IDE", "https://github.com"], launcher.LaunchedTargets);
        Assert.Single(hub.BroadcastedStates);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("antigravity", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task IdleAndDevModes_ExposeExpectedQuickButtonsCatalog()
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService([], log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        var idleState = service.GetCurrentState();
        Assert.Contains(idleState.Buttons, b =>
            b.Label == "Spotify" &&
            b.Command.Action == ActionType.LaunchApp &&
            b.Command.Parameters?["target"] == "spotify");
        Assert.Contains(idleState.Buttons, b =>
            b.Label == "YouTube" &&
            b.Command.Action == ActionType.LaunchApp &&
            b.Command.Parameters?["target"] == "https://www.youtube.com");
        Assert.Contains(idleState.Buttons, b =>
            b.Label == "Notepad" &&
            b.Command.Action == ActionType.LaunchApp &&
            b.Command.Parameters?["target"] == "notepad");

        var devState = await service.TrySetActiveModeAsync(DeckModeIds.Dev);
        Assert.NotNull(devState);
        Assert.Contains(devState!.Buttons, b => b.Label == "Terminal");
        Assert.Contains(devState.Buttons, b => b.Label == "Mic Mute");
        Assert.Contains(devState.Buttons, b =>
            b.Label == "Notepad" &&
            b.Command.Action == ActionType.LaunchApp &&
            b.Command.Parameters?["target"] == "notepad");
        Assert.DoesNotContain(devState.Buttons, b => b.Label == "YouTube");
    }

    [Theory]
    [InlineData(DeckModeIds.Idle)]
    [InlineData(DeckModeIds.Gaming)]
    [InlineData(DeckModeIds.Dev)]
    [InlineData(DeckModeIds.Studio)]
    public async Task EveryMode_ExposesUniversalSwitchAudioToggleButton(string modeId)
    {
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService([], log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        var state = await service.TrySetActiveModeAsync(modeId);

        Assert.NotNull(state);
        var expectedIcon = string.Equals(modeId, DeckModeIds.Gaming, StringComparison.OrdinalIgnoreCase)
            ? "headphones"
            : "speaker";
        Assert.Contains(state!.Buttons, b =>
            b.Label == "Switch Audio" &&
            b.Icon == expectedIcon &&
            b.Command.Action == ActionType.SwitchAudio &&
            b.Command.Parameters?["target"] == "toggle");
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
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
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
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        Assert.Equal(["discord:", "spotify:", "com.epicgames.launcher://"], launcher.LaunchedTargets);

        await service.TrySetActiveModeAsync(DeckModeIds.Idle);
        Assert.Contains(205, windowProcesses.ClosedProcessIds);
    }

    [Fact]
    public async Task ModeTransition_NeverClosesAncestorTerminalChainHostingPcAgent()
    {
        var currentPid = Environment.ProcessId;
        var log = new List<string>();
        var windowProcesses = new RecordingWindowProcessService(
            [
                new ProcessSnapshot(1000, "WindowsTerminal", HasMainWindow: true, SessionId: 1, ParentProcessId: 0),
                new ProcessSnapshot(1001, "powershell", HasMainWindow: true, SessionId: 1, ParentProcessId: 1000),
                new ProcessSnapshot(1002, "dotnet", HasMainWindow: false, SessionId: 1, ParentProcessId: 1001),
                new ProcessSnapshot(currentPid, "MobileStreamDeck.Agent", HasMainWindow: false, SessionId: 1, ParentProcessId: 1002),
                new ProcessSnapshot(2000, "notepad", HasMainWindow: true, SessionId: 1, ParentProcessId: 51)
            ],
            log);
        var launcher = new RecordingProcessLauncher(log);
        var audioDevices = new RecordingAudioDeviceService(
            [
                new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
                new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
            ],
            log);
        var hub = new RecordingDeckHubContext(log);
        var service = CreateProfileService(windowProcesses, launcher, audioDevices, hub);

        await service.TrySetActiveModeAsync(DeckModeIds.Gaming);
        await service.TrySetActiveModeAsync(DeckModeIds.Idle);

        Assert.DoesNotContain(currentPid, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1002, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1001, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(1000, windowProcesses.ClosedProcessIds);
        Assert.Contains(2000, windowProcesses.ClosedProcessIds);
    }

    private DeckProfileService CreateProfileService(
        RecordingWindowProcessService windowProcesses,
        RecordingProcessLauncher launcher,
        RecordingAudioDeviceService audioDevices,
        RecordingDeckHubContext hub,
        Func<string, bool>? fileExists = null,
        ILogger<DeckProfileService>? logger = null)
    {
        var config = new DeckConfigurationService(ConfigPath);
        var clean = new CleanService(windowProcesses, config);
        var audioOutput = new AudioOutputService(audioDevices, config);
        return new DeckProfileService(
            config,
            hub,
            audioDevices,
            clean,
            audioOutput,
            launcher,
            windowProcesses,
            logger,
            fileExists ?? (_ => false));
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

    private sealed class RecordingProcessLauncher(List<string> log, Func<string, bool>? onStart = null) : IProcessLauncher
    {
        public List<string> LaunchedTargets { get; } = [];

        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true)
        {
            var result = onStart?.Invoke(fileName) ?? true;
            if (!result)
            {
                return false;
            }

            LaunchedTargets.Add(fileName);
            log.Add($"launch:{fileName}");
            return true;
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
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
