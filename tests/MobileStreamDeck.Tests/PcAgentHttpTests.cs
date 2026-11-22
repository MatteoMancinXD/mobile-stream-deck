using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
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
        Assert.Equal("Autoparlanti (Echo dot)", configuration.DefaultAudioDevice);
        Assert.Equal("Cuffie (HyperX Cloud 3)", configuration.GamingAudioDevice);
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
            new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: false)
        ]);
        using var agent = StartAgent(audioDevices: audioDevices);
        var client = AuthorizedClient(agent);

        var initialState = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.NotNull(initialState?.ActiveAudioDevice);
        Assert.Equal("Autoparlanti (Echo dot)", initialState!.ActiveAudioDevice!.Name);

        var switchResponse = await client.PostAsJsonAsync(
            "/api/commands",
            new CommandRequest(ActionType.SwitchAudio, new Dictionary<string, string> { ["target"] = "gaming" }));
        Assert.Equal(HttpStatusCode.OK, switchResponse.StatusCode);

        var switchResult = await switchResponse.Content.ReadFromJsonAsync<CommandResult>();
        Assert.True(switchResult!.Success);
        Assert.Equal(ActionType.SwitchAudio, switchResult.Action);

        var updatedState = await client.GetFromJsonAsync<DeckState>("/api/deck/state");
        Assert.Equal("Cuffie (HyperX Cloud 3)", updatedState!.ActiveAudioDevice?.Name);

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
            new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: true),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: false)
        ]);
        var launcher = new RecordingProcessLauncher();
        using var agent = StartAgent(windowProcesses, audioDevices, launcher);
        var client = AuthorizedClient(agent);

        var gamingResponse = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("gaming"));
        Assert.Equal(HttpStatusCode.OK, gamingResponse.StatusCode);
        var gamingState = await gamingResponse.Content.ReadFromJsonAsync<DeckState>();
        Assert.Equal("Cuffie (HyperX Cloud 3)", gamingState!.ActiveAudioDevice?.Name);
        Assert.Equal(["discord:", "spotify:", "uplay://"], launcher.LaunchedTargets);

        var config = await client.GetFromJsonAsync<DeckConfiguration>("/api/deck/configuration");
        var updateResponse = await client.PutAsJsonAsync("/api/deck/configuration", config! with { SelectedGamingLauncherId = "steam" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal(["discord:", "spotify:", "uplay://"], launcher.LaunchedTargets);

        launcher.LaunchedTargets.Clear();
        var studioResponse = await client.PostAsJsonAsync("/api/deck/mode", new SetModeRequest("studio"));
        Assert.Equal(HttpStatusCode.OK, studioResponse.StatusCode);
        var studioState = await studioResponse.Content.ReadFromJsonAsync<DeckState>();
        Assert.Equal("Autoparlanti (Echo dot)", studioState!.ActiveAudioDevice?.Name);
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
            new AudioDeviceInfo("dev-1", "Autoparlanti (Echo dot)", IsDefault: false),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud 3)", IsDefault: true)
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
        Assert.Equal("Autoparlanti (Echo dot)", state.ActiveAudioDevice?.Name);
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
        IProcessLauncher? processLauncher = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DeckConfiguration:Path", ConfigPath);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IProcessLauncher>(processLauncher ?? new NoOpProcessLauncher());
                services.AddSingleton<IInputSender, NoOpInputSender>();
                services.AddSingleton<ISystemActions, NoOpSystemActions>();
                services.AddSingleton<IWindowProcessService>(windowProcesses ?? new FakeWindowProcessService([]));
                services.AddSingleton<IAudioDeviceService>(audioDevices ?? new FakeAudioDeviceService([]));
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

    private sealed class RecordingProcessLauncher : IProcessLauncher
    {
        public List<string> LaunchedTargets { get; } = [];

        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true)
        {
            LaunchedTargets.Add(fileName);
            return true;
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
}
