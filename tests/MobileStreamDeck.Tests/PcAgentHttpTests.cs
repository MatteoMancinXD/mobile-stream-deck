using System.ComponentModel;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

/// <summary>
/// End-to-end tests through the PC Agent HTTP pipeline. Only leaf OS boundaries are faked and the
/// Deck Configuration lives in a temporary JSON file, never the user's real configuration.
/// </summary>
public sealed class PcAgentHttpTests : IDisposable
{
    private const string Token = "test-pairing-token";
    private readonly string _configDirectory = Path.Combine(Path.GetTempPath(), "msd-tests", Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(_configDirectory, "deck-configuration.json");

    public PcAgentHttpTests()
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
    public async Task ProtectedRoute_WithoutPairingToken_IsRejected()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = agent.CreateClient();

        var response = await client.GetAsync("/api/deck/state");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("X-Pairing-Token", Token)]
    [InlineData("Authorization", "Bearer " + Token)]
    public async Task ProtectedRoute_WithValidPairingToken_Succeeds(string header, string value)
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = agent.CreateClient();
        client.DefaultRequestHeaders.Add(header, value);

        var response = await client.GetAsync("/api/deck/state");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedRoute_WithWrongPairingToken_IsRejected()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = agent.CreateClient();
        client.DefaultRequestHeaders.Add("X-Pairing-Token", "not-the-token");

        var response = await client.GetAsync("/api/deck/state");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/")]
    public async Task HealthAndWebTester_AreReachableWithoutPairingToken(string path)
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();

        var response = await agent.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SignalRHub_WithoutPairingToken_IsRejected()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();

        var response = await agent.CreateClient().PostAsync("/hubs/deck/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignalRHub_WithPairingTokenAsAccessToken_Negotiates()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();

        var response = await agent.CreateClient().PostAsync($"/hubs/deck/negotiate?negotiateVersion=1&access_token={Token}", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DeckConfiguration_MissingFields_FallBackToDefaults()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();

        var configuration = await AuthorizedClient(agent).GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");

        Assert.NotNull(configuration);
        Assert.Equal(Token, configuration!.PairingToken);
        Assert.Equal("Altoparlanti (Echo Dot-7AW)", configuration.DefaultAudioDevice);
        Assert.Equal("Cuffie (HyperX Cloud III)", configuration.GamingAudioDevice);
        Assert.Equal("ubisoft", configuration.SelectedGamingLauncherId);
        Assert.Equal(["ubisoft", "steam", "epic"], configuration.LauncherPresets.Select(p => p.Id));
        Assert.Contains("chrome", configuration.SafetyWhitelist);
        Assert.Contains("ArtCraft", configuration.SafetyWhitelist);
        Assert.Equal(["gaming", "dev", "studio"], configuration.Modes.Select(m => m.Id));
        Assert.Contains("https://github.com", configuration.Modes.Single(m => m.Id == "dev").Urls);
        Assert.Equal(
            ["https://notebooklm.google.com", "https://webeep.polimi.it"],
            configuration.Modes.Single(m => m.Id == "studio").Urls);
    }

    [Fact]
    public async Task DeckConfiguration_Update_SurvivesAgentRestart()
    {
        SeedConfiguration(Token);
        using (var agent = StartAgent())
        {
            var client = AuthorizedClient(agent);
            var current = await client.GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");
            var updated = current! with
            {
                SelectedGamingLauncherId = "steam",
                SafetyWhitelist = [.. current.SafetyWhitelist, "Code"]
            };

            var response = await client.PutAsJsonAsync("/api/deck/configuration", updated);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var restarted = StartAgent();
        var reloaded = await AuthorizedClient(restarted).GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");

        Assert.Equal("steam", reloaded!.SelectedGamingLauncherId);
        Assert.Contains("Code", reloaded.SafetyWhitelist);
    }

    [Fact]
    public async Task DeckConfiguration_UpdateWithUnknownLauncherPreset_IsRejectedAndNotPersisted()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = AuthorizedClient(agent);
        var current = await client.GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");

        var response = await client.PutAsJsonAsync(
            "/api/deck/configuration",
            current! with { SelectedGamingLauncherId = "gog" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var after = await client.GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");
        Assert.Equal("ubisoft", after!.SelectedGamingLauncherId);
    }

    [Fact]
    public async Task DeckConfiguration_UpdateWithBlankPairingToken_IsRejected()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = AuthorizedClient(agent);
        var current = await client.GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");

        var response = await client.PutAsJsonAsync("/api/deck/configuration", current! with { PairingToken = " " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeckConfiguration_UpdatedPairingToken_ReplacesTheOldOne()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = AuthorizedClient(agent);
        var current = await client.GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");

        await client.PutAsJsonAsync("/api/deck/configuration", current! with { PairingToken = "rotated-token" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/deck/state")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AuthorizedClient(agent, "rotated-token").GetAsync("/api/deck/state")).StatusCode);
    }

    [Fact]
    public async Task FirstStart_WithoutConfigurationFile_PersistsDefaultsWithGeneratedPairingToken()
    {
        using var agent = StartAgent();
        _ = agent.Server; // boot the PC Agent

        Assert.True(File.Exists(ConfigPath));
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(ConfigPath));
        var generatedToken = json.RootElement.GetProperty("pairingToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(generatedToken));

        var response = await AuthorizedClient(agent, generatedToken!).GetAsync("/api/deck/state");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Deck_StartsIdle_AndActivatingAModeReplacesThePreviousOne()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = AuthorizedClient(agent);

        var initial = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.Equal("idle", initial!.ActiveModeId);

        await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("gaming"));
        var response = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("dev"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var state = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.Equal("dev", state!.ActiveModeId);
        Assert.Equal(["dev"], state.AvailableModes.Where(m => m.IsActive).Select(m => m.Id));
        Assert.Equal(["idle", "gaming", "dev", "studio"], state.AvailableModes.Select(m => m.Id));
    }

    [Fact]
    public async Task Deck_ReturningToIdle_LeavesNoModeActive()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = AuthorizedClient(agent);
        await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("studio"));

        await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("idle"));

        var state = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.Equal("idle", state!.ActiveModeId);
        Assert.Equal(["idle"], state.AvailableModes.Where(m => m.IsActive).Select(m => m.Id));
    }

    [Fact]
    public async Task Deck_UnknownMode_IsRejectedAndKeepsCurrentMode()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = AuthorizedClient(agent);
        await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("gaming"));

        var response = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("party"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var state = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.Equal("gaming", state!.ActiveModeId);
    }

    [Fact]
    public async Task Clean_ViaHttpRequiresPairingToken_AndReturnsStructuredSummary()
    {
        SeedConfiguration(Token);
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(101, "notepad", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(102, "chrome", HasMainWindow: true, SessionId: 1)
        ]);
        using var agent = StartAgent(windowProcesses);

        var unauthResponse = await agent.CreateClient().PostAsync("/api/deck/clean", null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResponse.StatusCode);

        var client = AuthorizedClient(agent);
        var state = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.Contains(state!.Buttons, b => b.Command.Action == ActionType.Clean);

        var cleanResponse = await client.PostAsync("/api/deck/clean", null);
        Assert.Equal(HttpStatusCode.OK, cleanResponse.StatusCode);

        var result = await cleanResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal(ActionType.Clean, result.Action);
        Assert.Equal([102], windowProcesses.TrimmedProcessIds);
        Assert.Equal([101], windowProcesses.ClosedProcessIds);

        using var json = System.Text.Json.JsonDocument.Parse(await cleanResponse.Content.ReadAsStringAsync());
        var data = json.RootElement.GetProperty("data");
        Assert.Equal(["notepad"], data.GetProperty("closedProcesses").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(["chrome"], data.GetProperty("skippedProtectedProcesses").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Clean_ViaCommandsEndpointAndWebTester_IsExposed()
    {
        SeedConfiguration(Token);
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(101, "notepad", HasMainWindow: true, SessionId: 1)
        ]);
        using var agent = StartAgent(windowProcesses);

        var html = await agent.CreateClient().GetStringAsync("/");
        Assert.Contains("id=\"cleanBtn\"", html);
        Assert.Contains("/api/deck/clean", html);

        var commandResponse = await AuthorizedClient(agent).PostAsJsonAsync(
            "/api/commands",
            new CommandRequest(ActionType.Clean));
        Assert.Equal(HttpStatusCode.OK, commandResponse.StatusCode);

        var result = await commandResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.True(result!.Success);
        Assert.Equal(ActionType.Clean, result.Action);
        Assert.Equal([101], windowProcesses.ClosedProcessIds);
    }

    [Fact]
    public async Task Clean_OverSignalRHub_ExecutesCleanAndBroadcastsCommandExecuted()
    {
        SeedConfiguration(Token);
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(101, "notepad", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(102, "chrome", HasMainWindow: true, SessionId: 1)
        ]);
        using var agent = StartAgent(windowProcesses);
        _ = agent.Server;

        var wsClient = agent.Server.CreateWebSocketClient();
        using var socket = await wsClient.ConnectAsync(
            new Uri($"ws://localhost/hubs/deck?access_token={Token}"),
            CancellationToken.None);

        const char RecordSeparator = '\u001e';
        async Task SendSignalRAsync(string jsonPayload)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(jsonPayload + RecordSeparator);
            await socket.SendAsync(bytes, System.Net.WebSockets.WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
        }

        async Task<string> ReceiveFramesAsync()
        {
            var buffer = new byte[8192];
            var sb = new System.Text.StringBuilder();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!sb.ToString().Contains("\"invocationId\":\"clean-1\"", StringComparison.Ordinal))
            {
                var segment = await socket.ReceiveAsync(buffer, cts.Token);
                sb.Append(System.Text.Encoding.UTF8.GetString(buffer, 0, segment.Count));
                if (segment.MessageType == System.Net.WebSockets.WebSocketMessageType.Close)
                {
                    break;
                }
            }

            return sb.ToString();
        }

        await SendSignalRAsync("""{"protocol":"json","version":1}""");
        await SendSignalRAsync("""{"type":1,"invocationId":"clean-1","target":"Clean","arguments":[]}""");

        var frames = await ReceiveFramesAsync();
        Assert.Contains("\"target\":\"CommandExecuted\"", frames);
        Assert.Contains("\"invocationId\":\"clean-1\"", frames);
        Assert.Contains("\"notepad\"", frames);
        Assert.Contains("\"chrome\"", frames);
        Assert.Equal([101], windowProcesses.ClosedProcessIds);
        Assert.Equal([102], windowProcesses.TrimmedProcessIds);
    }

    [Fact]
    public async Task SwitchAudio_UpdatesDeckStateActiveAudioDevice_AndMissingDeviceFailsGracefully()
    {
        SeedConfiguration(Token);
        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
        ]);
        using var agent = StartAgent(audioDevices: audioDevices);
        var client = AuthorizedClient(agent);

        var initialState = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.NotNull(initialState?.ActiveAudioDevice);
        Assert.Equal("Altoparlanti (Echo Dot-7AW)", initialState!.ActiveAudioDevice!.Name);

        var switchResponse = await client.PostAsJsonAsync(
            "/api/commands",
            new CommandRequest(ActionType.SwitchAudio, new Dictionary<string, string> { ["target"] = "gaming" }));
        Assert.Equal(HttpStatusCode.OK, switchResponse.StatusCode);

        var switchResult = await switchResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.True(switchResult!.Success);
        Assert.Equal(ActionType.SwitchAudio, switchResult.Action);

        var updatedState = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.Equal("Cuffie (HyperX Cloud III)", updatedState!.ActiveAudioDevice?.Name);

        var missingResponse = await client.PostAsJsonAsync(
            "/api/commands",
            new CommandRequest(ActionType.SwitchAudio, new Dictionary<string, string> { ["target"] = "Unplugged Speaker" }));
        Assert.Equal(HttpStatusCode.OK, missingResponse.StatusCode);

        var missingResult = await missingResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.False(missingResult!.Success);
        Assert.Equal("AUDIO_DEVICE_NOT_FOUND", missingResult.ErrorCode);

        var html = await agent.CreateClient().GetStringAsync("/");
        Assert.Contains("activeAudioLabel", html);
        Assert.Contains("SwitchAudio", html);
    }

    [Fact]
    public async Task ModeTransition_ViaHttp_ExecutesSmartDiffAudioRestoreAndDeferredLauncherPreset()
    {
        SeedConfiguration(Token);
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(201, "Discord", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(202, "Spotify", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(203, "upc", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(204, "chrome", HasMainWindow: true, SessionId: 1)
        ]);
        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
        ]);
        var launcher = new RecordingProcessLauncher();
        using var agent = StartAgent(windowProcesses, audioDevices, launcher);
        var client = AuthorizedClient(agent);

        var gamingResponse = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("gaming"));
        Assert.Equal(HttpStatusCode.OK, gamingResponse.StatusCode);
        var gamingState = await gamingResponse.Content.ReadFromJsonAsync<DeckState>();
        Assert.Equal("Cuffie (HyperX Cloud III)", gamingState!.ActiveAudioDevice?.Name);
        Assert.Equal(["discord:", "spotify:", "uplay://"], launcher.LaunchedTargets);

        var config = await client.GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");
        var updateResponse = await client.PutAsJsonAsync("/api/deck/configuration", config! with { SelectedGamingLauncherId = "steam" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal(["discord:", "spotify:", "uplay://"], launcher.LaunchedTargets);

        launcher.LaunchedTargets.Clear();
        var studioResponse = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("studio"));
        Assert.Equal(HttpStatusCode.OK, studioResponse.StatusCode);
        var studioState = await studioResponse.Content.ReadFromJsonAsync<DeckState>();
        Assert.Equal("Altoparlanti (Echo Dot-7AW)", studioState!.ActiveAudioDevice?.Name);
        Assert.Contains(201, windowProcesses.ClosedProcessIds);
        Assert.Contains(203, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(202, windowProcesses.ClosedProcessIds);
        Assert.DoesNotContain(204, windowProcesses.ClosedProcessIds);
        Assert.Equal(
            ["https://notebooklm.google.com", "https://webeep.polimi.it", "spotify:search:Lofi%20Study%202026"],
            launcher.LaunchedTargets);

        launcher.LaunchedTargets.Clear();
        var nextGamingResponse = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("gaming"));
        Assert.Equal(HttpStatusCode.OK, nextGamingResponse.StatusCode);
        Assert.Equal(["discord:", "spotify:", "steam://open/main"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task FullReset_ViaHttp_RequiresToken_ClosesWhitelistedAndNormalApps_RestoresAudio_AndReturnsToIdle()
    {
        SeedConfiguration(Token);
        var windowProcesses = new FakeWindowProcessService(
        [
            new ProcessSnapshot(101, "chrome", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(102, "WINWORD", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(103, "Discord", HasMainWindow: true, SessionId: 1),
            new ProcessSnapshot(104, "bg-worker", HasMainWindow: false, SessionId: 1)
        ]);
        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: false),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: true)
        ]);
        using var agent = StartAgent(windowProcesses, audioDevices);

        var unauthResponse = await agent.CreateClient().PostAsync("/api/deck/full-reset", null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResponse.StatusCode);

        var client = AuthorizedClient(agent);
        await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("gaming"));
        windowProcesses.ClosedProcessIds.Clear();
        windowProcesses.TrimmedProcessIds.Clear();

        var resetResponse = await client.PostAsync("/api/deck/full-reset", null);
        Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);

        var result = await resetResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal(ActionType.FullReset, result.Action);

        Assert.Contains(101, windowProcesses.ClosedProcessIds);
        Assert.Contains(102, windowProcesses.ClosedProcessIds);
        Assert.Contains(103, windowProcesses.ClosedProcessIds);
        Assert.Contains(104, windowProcesses.TrimmedProcessIds);

        var state = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Idle, state!.ActiveModeId);
        Assert.Equal("Altoparlanti (Echo Dot-7AW)", state.ActiveAudioDevice?.Name);
    }

    [Fact]
    public async Task WebTester_DisplaysDistinctChiudiTuttoButtonWithTwoStepConfirmation()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();

        var html = await agent.CreateClient().GetStringAsync("/");

        Assert.Contains("CHIUDI TUTTO", html);
        Assert.Contains("/api/deck/full-reset", html);
        Assert.Contains("Conferma CHIUDI TUTTO", html);
    }

    [Theory]
    [InlineData(ActionType.SleepPc, "sleep", "SLEEP_FAILED")]
    [InlineData(ActionType.RestartPc, "restart", "RESTART_FAILED")]
    [InlineData(ActionType.ShutdownPc, "shutdown", "SHUTDOWN_FAILED")]
    public async Task PowerActions_ViaCommandsEndpoint_InvokeSystemActionsAndReturnStructuredResult(
        ActionType action,
        string expectedCall,
        string expectedErrorCode)
    {
        SeedConfiguration(Token);
        var system = new RecordingSystemActions();
        using var agent = StartAgent(systemActions: system);
        var client = AuthorizedClient(agent);

        var okResponse = await client.PostAsJsonAsync("/api/commands", new CommandRequest(action));
        Assert.Equal(HttpStatusCode.OK, okResponse.StatusCode);
        var okResult = await okResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.NotNull(okResult);
        Assert.True(okResult!.Success);
        Assert.Equal(action, okResult.Action);
        Assert.Equal([expectedCall], system.Calls);

        system.ShouldSucceed = false;
        var failResponse = await client.PostAsJsonAsync("/api/commands", new CommandRequest(action));
        Assert.Equal(HttpStatusCode.OK, failResponse.StatusCode);
        var failResult = await failResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.NotNull(failResult);
        Assert.False(failResult!.Success);
        Assert.Equal(expectedErrorCode, failResult.ErrorCode);
    }

    [Fact]
    public async Task DeckState_Exposes12OrderedBaseButtons_AndUpTo3ModeButtons()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();
        var client = AuthorizedClient(agent);

        var idleState = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.NotNull(idleState);
        Assert.Equal(16, idleState!.Buttons.Count);
        Assert.Equal(
            [
                "Volume -",
                "Volume +",
                "Mute",
                "Prev",
                "Play/Pause",
                "Next",
                "Switch Audio",
                "Spotify",
                "YouTube",
                "Notepad",
                "Clean",
                "System Stats",
                "Lock PC",
                "Sleep",
                "Restart",
                "Shutdown"
            ],
            idleState.Buttons.Select(b => b.Label));
        Assert.All(idleState.Buttons, b => Assert.False(string.IsNullOrWhiteSpace(b.Icon)));
        Assert.Equal(
            [
                ActionType.VolumeDown,
                ActionType.VolumeUp,
                ActionType.VolumeMute,
                ActionType.MediaPrevious,
                ActionType.MediaPlayPause,
                ActionType.MediaNext,
                ActionType.SwitchAudio,
                ActionType.LaunchApp,
                ActionType.LaunchApp,
                ActionType.LaunchApp,
                ActionType.Clean,
                ActionType.GetSystemStats,
                ActionType.LockScreen,
                ActionType.SleepPc,
                ActionType.RestartPc,
                ActionType.ShutdownPc
            ],
            idleState.Buttons.Select(b => b.Command.Action));

        var modeResponse = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest(DeckModeIds.Gaming));
        Assert.Equal(HttpStatusCode.OK, modeResponse.StatusCode);
        var gamingState = await modeResponse.Content.ReadFromJsonAsync<DeckState>();
        Assert.NotNull(gamingState);
        Assert.Equal(16, gamingState!.Buttons.Count);
    }

    [Fact]
    public async Task WebTester_PromptsForConfirmationBeforeRestartOrShutdown()
    {
        SeedConfiguration(Token);
        using var agent = StartAgent();

        var html = await agent.CreateClient().GetStringAsync("/");

        Assert.Contains("RestartPc", html);
        Assert.Contains("ShutdownPc", html);
        Assert.Contains("confirm(", html);
    }

    [Fact]
    public async Task DevModeTransition_OverHttp_ResolvesAntigravityExecutableThroughProcessLauncher()
    {
        SeedConfiguration(Token);
        var launcher = new RecordingProcessLauncher();
        using var agent = StartAgent(processLauncher: launcher);
        var client = AuthorizedClient(agent);

        var response = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest(DeckModeIds.Dev));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var localAntigravity = Path.Combine(localAppData, "Programs", "Antigravity", "Antigravity.exe");
        var expectedFirstTarget = File.Exists(localAntigravity) ? localAntigravity : "antigravity";
        Assert.Equal([expectedFirstTarget, ResolveExpectedAntigravityIdeTarget(), "https://github.com"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task DevModeTransition_OverHttp_WhenAntigravityFailsToLaunch_ReturnsOkAndStillOpensGitHub()
    {
        SeedConfiguration(Token);
        var launcher = new RecordingProcessLauncher(target =>
        {
            if (string.Equals(Path.GetFileNameWithoutExtension(target), "antigravity", StringComparison.OrdinalIgnoreCase))
            {
                throw new Win32Exception("The system cannot find the file specified.");
            }

            return true;
        });
        using var agent = StartAgent(processLauncher: launcher);
        var client = AuthorizedClient(agent);

        var response = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest(DeckModeIds.Dev));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var state = await response.Content.ReadFromJsonAsync<DeckState>();
        Assert.NotNull(state);
        Assert.Equal(DeckModeIds.Dev, state!.ActiveModeId);
        Assert.Equal([ResolveExpectedAntigravityIdeTarget(), "https://github.com"], launcher.LaunchedTargets);
    }

    [Fact]
    public async Task DevModeTransition_OverSignalR_WhenAntigravityFailsToLaunch_CompletesAndBroadcastsState()
    {
        SeedConfiguration(Token);
        var launcher = new RecordingProcessLauncher(target =>
        {
            if (string.Equals(Path.GetFileNameWithoutExtension(target), "antigravity", StringComparison.OrdinalIgnoreCase))
            {
                throw new Win32Exception("The system cannot find the file specified.");
            }

            return true;
        });
        var broadcasted = new List<DeckState>();
        using var agent = StartAgent(
            processLauncher: launcher,
            configureServices: services =>
                services.AddSingleton<IHubContext<DeckHub, IDeckHubClient>>(new RecordingDeckHubContext(broadcasted)));

        using var scope = agent.Services.CreateScope();
        var hub = new DeckHub(
            scope.ServiceProvider.GetRequiredService<CommandDispatcher>(),
            scope.ServiceProvider.GetRequiredService<DeckProfileService>(),
            scope.ServiceProvider.GetRequiredService<DeckConfigurationService>())
        {
            Context = new FakeHubCallerContext()
        };

        var state = await hub.SetMode(DeckModeIds.Dev);

        Assert.Equal(DeckModeIds.Dev, state.ActiveModeId);
        Assert.Equal([ResolveExpectedAntigravityIdeTarget(), "https://github.com"], launcher.LaunchedTargets);
        Assert.Single(broadcasted);
        Assert.Equal(DeckModeIds.Dev, broadcasted[0].ActiveModeId);
    }

    [Fact]
    public async Task SetVolume_UpdatesMasterVolumeAndDeckState()
    {
        SeedConfiguration(Token);
        var volumeService = new FakeAudioVolumeService(initialVolume: 35, initialMuted: false);
        using var agent = StartAgent(configureServices: services =>
            services.AddSingleton<IAudioVolumeService>(volumeService));
        using var client = AuthorizedClient(agent);

        var initial = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.NotNull(initial);
        Assert.Equal(35, initial!.VolumePercent);
        Assert.False(initial.IsMuted);

        var response = await client.PostAsJsonAsync(
            "/api/commands",
            new CommandRequest(ActionType.SetVolume, new Dictionary<string, string> { ["level"] = "80" }));
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<CommandResult>();
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.Equal(80, volumeService.CurrentVolumePercent);

        var updated = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.NotNull(updated);
        Assert.Equal(80, updated!.VolumePercent);
        Assert.False(updated.IsMuted);
    }

    private static string ResolveExpectedAntigravityIdeTarget()
    {
        var localAntigravityIde = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Antigravity IDE",
            "Antigravity IDE.exe");
        return File.Exists(localAntigravityIde) ? localAntigravityIde : "Antigravity IDE";
    }

    private static HttpClient AuthorizedClient(WebApplicationFactory<Program> agent, string token = Token)
    {
        var client = agent.CreateClient();
        client.DefaultRequestHeaders.Add("X-Pairing-Token", token);
        return client;
    }

    private void SeedConfiguration(string pairingToken) =>
        File.WriteAllText(ConfigPath, $$"""{ "pairingToken": "{{pairingToken}}" }""");

    private WebApplicationFactory<Program> StartAgent(
        IWindowProcessService? windowProcesses = null,
        IAudioDeviceService? audioDevices = null,
        IProcessLauncher? processLauncher = null,
        ISystemActions? systemActions = null,
        Action<IServiceCollection>? configureServices = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DeckConfiguration:Path", ConfigPath);
            builder.UseSetting("Logging:File:Enabled", "false");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IProcessLauncher>(processLauncher ?? new NoOpProcessLauncher());
                services.AddSingleton<IInputSender, NoOpInputSender>();
                services.AddSingleton<ISystemActions>(systemActions ?? new NoOpSystemActions());
                services.AddSingleton<IWindowProcessService>(windowProcesses ?? new FakeWindowProcessService([]));
                services.AddSingleton<IAudioDeviceService>(audioDevices ?? new FakeAudioDeviceService([]));
                configureServices?.Invoke(services);
            });
        });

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

    private sealed class NoOpProcessLauncher : IProcessLauncher
    {
        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true) => true;
    }

    private sealed class RecordingProcessLauncher(Func<string, bool>? onStart = null) : IProcessLauncher
    {
        public List<string> LaunchedTargets { get; } = [];

        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true)
        {
            var started = onStart?.Invoke(fileName) ?? true;
            if (!started)
            {
                return false;
            }

            LaunchedTargets.Add(fileName);
            return true;
        }
    }

    private sealed class FakeHubCallerContext : HubCallerContext
    {
        public override string ConnectionId => "test-connection";
        public override string? UserIdentifier => null;
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override Microsoft.AspNetCore.Http.Features.IFeatureCollection Features { get; } =
            new Microsoft.AspNetCore.Http.Features.FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }

    private sealed class RecordingDeckHubContext(List<DeckState> broadcastedStates) : IHubContext<DeckHub, IDeckHubClient>
    {
        public IHubClients<IDeckHubClient> Clients { get; } = new RecordingClients(broadcastedStates);
        public IGroupManager Groups => throw new NotSupportedException();

        private sealed class RecordingClients(List<DeckState> broadcastedStates) : IHubClients<IDeckHubClient>
        {
            private readonly IDeckHubClient _client = new RecordingClient(broadcastedStates);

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

        private sealed class RecordingClient(List<DeckState> broadcastedStates) : IDeckHubClient
        {
            public Task DeckStateChanged(DeckState state)
            {
                broadcastedStates.Add(state);
                return Task.CompletedTask;
            }

            public Task CommandExecuted(CommandResult result) => Task.CompletedTask;
        }
    }

    private sealed class NoOpInputSender : IInputSender
    {
        public void SendKeyTap(ushort virtualKey) { }
        public void SendKeyCombo(IReadOnlyList<ushort> virtualKeys) { }
    }

    private sealed class NoOpSystemActions : ISystemActions
    {
        public bool LockWorkStation() => true;
        public bool Sleep() => true;
        public bool Restart() => true;
        public bool Shutdown() => true;
        public SystemStatsSnapshot GetStats() => new("TEST-PC", 1, 1, TimeSpan.Zero);
    }

    private sealed class RecordingSystemActions : ISystemActions
    {
        public bool ShouldSucceed { get; set; } = true;
        public List<string> Calls { get; } = [];

        public bool LockWorkStation()
        {
            Calls.Add("lock");
            return ShouldSucceed;
        }

        public bool Sleep()
        {
            Calls.Add("sleep");
            return ShouldSucceed;
        }

        public bool Restart()
        {
            Calls.Add("restart");
            return ShouldSucceed;
        }

        public bool Shutdown()
        {
            Calls.Add("shutdown");
            return ShouldSucceed;
        }

        public SystemStatsSnapshot GetStats() => new("TEST-PC", 1, 1, TimeSpan.Zero);
    }

    private sealed class FakeAudioDeviceService(IReadOnlyList<AudioDeviceInfo> devices) : IAudioDeviceService
    {
        private string? _defaultId = devices.FirstOrDefault(d => d.IsDefault)?.Id ?? devices.FirstOrDefault()?.Id;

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
            errorMessage = null;
            return true;
        }
    }

    private sealed class FakeAudioVolumeService(int initialVolume, bool initialMuted) : IAudioVolumeService
    {
        public int CurrentVolumePercent { get; private set; } = initialVolume;
        public bool CurrentMuted { get; private set; } = initialMuted;

        public AudioVolumeState? GetMasterVolume() => new(CurrentVolumePercent, CurrentMuted);

        public bool TrySetMasterVolume(int levelPercent, out string? errorMessage)
        {
            CurrentVolumePercent = levelPercent;
            errorMessage = null;
            return true;
        }

        public bool TryToggleMute(out AudioVolumeState? updatedVolume, out string? errorMessage)
        {
            CurrentMuted = !CurrentMuted;
            updatedVolume = new AudioVolumeState(CurrentVolumePercent, CurrentMuted);
            errorMessage = null;
            return true;
        }
    }
}
