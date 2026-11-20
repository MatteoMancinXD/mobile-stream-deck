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

    private static HttpClient AuthorizedClient(WebApplicationFactory<Program> agent, string token = Token)
    {
        var client = agent.CreateClient();
        client.DefaultRequestHeaders.Add("X-Pairing-Token", token);
        return client;
    }

    private void SeedConfiguration(string pairingToken) =>
        File.WriteAllText(ConfigPath, $$"""{ "pairingToken": "{{pairingToken}}" }""");

    private WebApplicationFactory<Program> StartAgent() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DeckConfiguration:Path", ConfigPath);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IProcessLauncher, NoOpProcessLauncher>();
                services.AddSingleton<IInputSender, NoOpInputSender>();
                services.AddSingleton<ISystemActions, NoOpSystemActions>();
            });
        });

    private sealed class NoOpProcessLauncher : IProcessLauncher
    {
        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true) => true;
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
}
