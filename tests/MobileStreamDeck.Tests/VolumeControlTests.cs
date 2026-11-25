using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

public sealed class VolumeControlTests : IDisposable
{
    private readonly string _configDirectory = Path.Combine(Path.GetTempPath(), "msd-volume-tests", Guid.NewGuid().ToString("N"));

    public VolumeControlTests()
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
    public async Task SetVolume_ValidLevel_SetsMasterVolumeOnSeamAndReturnsOk()
    {
        var volumeService = new FakeAudioVolumeService(initialVolume: 30, initialMuted: false);
        var dispatcher = new CommandDispatcher([new SetVolumeCommandHandler(volumeService)]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SetVolume,
            new Dictionary<string, string> { ["level"] = "72" }));

        Assert.True(result.Success);
        Assert.Equal(ActionType.SetVolume, result.Action);
        Assert.Equal(72, volumeService.CurrentVolumePercent);
        Assert.NotNull(result.Data);
        Assert.Equal(72, result.Data!["volumePercent"]);
        Assert.Equal(false, result.Data["isMuted"]);
    }

    [Fact]
    public async Task SetVolume_MissingLevel_ReturnsMissingParameterErrorWithoutCallingSeam()
    {
        var volumeService = new FakeAudioVolumeService(initialVolume: 30, initialMuted: false);
        var dispatcher = new CommandDispatcher([new SetVolumeCommandHandler(volumeService)]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.SetVolume));

        Assert.False(result.Success);
        Assert.Equal("MISSING_PARAMETER", result.ErrorCode);
        Assert.Equal(30, volumeService.CurrentVolumePercent);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("101")]
    [InlineData("abc")]
    [InlineData("50.5")]
    public async Task SetVolume_InvalidOrOutOfRangeLevel_ReturnsInvalidVolumeLevelError(string rawLevel)
    {
        var volumeService = new FakeAudioVolumeService(initialVolume: 45, initialMuted: false);
        var dispatcher = new CommandDispatcher([new SetVolumeCommandHandler(volumeService)]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SetVolume,
            new Dictionary<string, string> { ["level"] = rawLevel }));

        Assert.False(result.Success);
        Assert.Equal("INVALID_VOLUME_LEVEL", result.ErrorCode);
        Assert.Equal(45, volumeService.CurrentVolumePercent);
    }

    [Fact]
    public async Task SetVolume_WhenSeamFails_ReturnsSetVolumeFailed()
    {
        var volumeService = new FakeAudioVolumeService(initialVolume: 45, initialMuted: false)
        {
            ShouldFailSet = true
        };
        var dispatcher = new CommandDispatcher([new SetVolumeCommandHandler(volumeService)]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SetVolume,
            new Dictionary<string, string> { ["level"] = "60" }));

        Assert.False(result.Success);
        Assert.Equal("SET_VOLUME_FAILED", result.ErrorCode);
    }

    [Fact]
    public async Task SetVolume_BroadcastsUpdatedDeckStateWithVolumePercentAndMuteState()
    {
        var volumeService = new FakeAudioVolumeService(initialVolume: 25, initialMuted: true);
        var hub = new RecordingDeckHubContext();
        var configService = new DeckConfigurationService(Path.Combine(_configDirectory, "deck-configuration.json"));
        var profileService = new DeckProfileService(configService, hub, audioVolume: volumeService);
        var dispatcher = new CommandDispatcher([new SetVolumeCommandHandler(volumeService, profileService)]);

        var initialState = profileService.GetCurrentState();
        Assert.Equal(25, initialState.VolumePercent);
        Assert.True(initialState.IsMuted);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SetVolume,
            new Dictionary<string, string> { ["level"] = "85" }));

        Assert.True(result.Success);
        var broadcasted = Assert.Single(hub.BroadcastedStates);
        Assert.Equal(85, broadcasted.VolumePercent);
        Assert.True(broadcasted.IsMuted);
    }

    [Fact]
    public async Task VolumeMute_TogglesMuteViaCoreAudioSeamAndBroadcastsDeckState()
    {
        var volumeService = new FakeAudioVolumeService(initialVolume: 60, initialMuted: false);
        var hub = new RecordingDeckHubContext();
        var configService = new DeckConfigurationService(Path.Combine(_configDirectory, "deck-configuration.json"));
        var profileService = new DeckProfileService(configService, hub, audioVolume: volumeService);
        var dispatcher = new CommandDispatcher([
            new MediaVolumeCommandHandler(new NoOpInputSender(), profileService, volumeService)
        ]);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.VolumeMute));

        Assert.True(result.Success);
        Assert.True(volumeService.CurrentMuted);
        var broadcasted = Assert.Single(hub.BroadcastedStates);
        Assert.Equal(60, broadcasted.VolumePercent);
        Assert.True(broadcasted.IsMuted);
    }

    private sealed class NoOpInputSender : IInputSender
    {
        public void SendKeyTap(ushort virtualKey) { }
        public void SendKeyCombo(IReadOnlyList<ushort> virtualKeys) { }
    }

    private sealed class FakeAudioVolumeService(int initialVolume, bool initialMuted) : IAudioVolumeService
    {
        public int CurrentVolumePercent { get; private set; } = initialVolume;
        public bool CurrentMuted { get; private set; } = initialMuted;
        public bool ShouldFailSet { get; init; }

        public AudioVolumeState? GetMasterVolume() => new(CurrentVolumePercent, CurrentMuted);

        public bool TrySetMasterVolume(int levelPercent, out string? errorMessage)
        {
            if (ShouldFailSet)
            {
                errorMessage = "Simulated CoreAudio error";
                return false;
            }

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

    private sealed class RecordingDeckHubContext : IHubContext<DeckHub, IDeckHubClient>
    {
        public List<DeckState> BroadcastedStates { get; } = [];
        public IHubClients<IDeckHubClient> Clients => new RecordingClients(BroadcastedStates);
        public IGroupManager Groups => throw new NotSupportedException();

        private sealed class RecordingClients(List<DeckState> states) : IHubClients<IDeckHubClient>
        {
            private readonly IDeckHubClient _client = new RecordingClient(states);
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

        private sealed class RecordingClient(List<DeckState> states) : IDeckHubClient
        {
            public Task DeckStateChanged(DeckState state)
            {
                states.Add(state);
                return Task.CompletedTask;
            }

            public Task CommandExecuted(CommandResult result) => Task.CompletedTask;
        }
    }
}
