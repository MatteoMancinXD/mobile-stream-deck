using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

public sealed class AudioOutputTests : IDisposable
{
    private readonly string _configDirectory = Path.Combine(Path.GetTempPath(), "msd-audio-tests", Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(_configDirectory, "deck-configuration.json");

    public AudioOutputTests()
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
    public async Task SwitchAudio_ExactMatchCaseInsensitive_SwitchesDefaultPlaybackDevice()
    {
        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
        ]);
        var dispatcher = CreateDispatcher(audioDevices);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SwitchAudio,
            new Dictionary<string, string> { ["target"] = "cuffie (hyperx cloud iii)" }));

        Assert.True(result.Success);
        Assert.Equal("dev-2", audioDevices.CurrentDefaultId);
        Assert.Equal("Cuffie (HyperX Cloud III)", audioDevices.GetDefaultPlaybackDevice()?.Name);
    }

    [Fact]
    public async Task SwitchAudio_PartialMatchAgainstConfiguredDevices_SwitchesDefaultPlaybackDevice()
    {
        File.WriteAllText(ConfigPath, """
            {
              "defaultAudioDevice": "echo dot",
              "gamingAudioDevice": "hyperx"
            }
            """);

        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
        ]);
        var dispatcher = CreateDispatcher(audioDevices);

        var gamingResult = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SwitchAudio,
            new Dictionary<string, string> { ["target"] = "gaming" }));

        Assert.True(gamingResult.Success);
        Assert.Equal("dev-2", audioDevices.CurrentDefaultId);

        var defaultResult = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SwitchAudio,
            new Dictionary<string, string> { ["target"] = "default" }));

        Assert.True(defaultResult.Success);
        Assert.Equal("dev-1", audioDevices.CurrentDefaultId);
    }

    [Fact]
    public async Task SwitchAudio_MissingOrUnpluggedDevice_FailsGracefullyWithoutChangingDefault()
    {
        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true)
        ]);
        var dispatcher = CreateDispatcher(audioDevices);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SwitchAudio,
            new Dictionary<string, string> { ["target"] = "Cuffie (HyperX Cloud III)" }));

        Assert.False(result.Success);
        Assert.Equal("AUDIO_DEVICE_NOT_FOUND", result.ErrorCode);
        Assert.Contains("HyperX Cloud III", result.Message);
        Assert.Contains("Altoparlanti (Echo Dot-7AW)", result.Message);
        Assert.Equal("dev-1", audioDevices.CurrentDefaultId);
    }

    [Fact]
    public async Task SwitchAudio_MissingTargetParameter_ReturnsMissingParameterError()
    {
        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true)
        ]);
        var dispatcher = CreateDispatcher(audioDevices);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.SwitchAudio));

        Assert.False(result.Success);
        Assert.Equal("MISSING_PARAMETER", result.ErrorCode);
    }

    [Fact]
    public async Task SwitchAudio_EmptyConfiguredDeviceName_FailsWithNotFoundInsteadOfMatchingFirstDevice()
    {
        File.WriteAllText(ConfigPath, """
            {
              "gamingAudioDevice": ""
            }
            """);

        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true)
        ]);
        var dispatcher = CreateDispatcher(audioDevices);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SwitchAudio,
            new Dictionary<string, string> { ["target"] = "gaming" }));

        Assert.False(result.Success);
        Assert.Equal("AUDIO_DEVICE_NOT_FOUND", result.ErrorCode);
    }

    [Fact]
    public async Task SwitchAudio_Toggle_SwitchesBetweenDefaultAndGamingInBothDirections()
    {
        var audioDevices = new FakeAudioDeviceService(
        [
            new AudioDeviceInfo("dev-1", "Altoparlanti (Echo Dot-7AW)", IsDefault: true),
            new AudioDeviceInfo("dev-2", "Cuffie (HyperX Cloud III)", IsDefault: false)
        ]);
        var dispatcher = CreateDispatcher(audioDevices);

        var toHeadset = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SwitchAudio,
            new Dictionary<string, string> { ["target"] = "toggle" }));

        Assert.True(toHeadset.Success);
        Assert.Equal("dev-2", audioDevices.CurrentDefaultId);
        Assert.Equal("Cuffie (HyperX Cloud III)", audioDevices.GetDefaultPlaybackDevice()?.Name);

        var toSpeakers = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.SwitchAudio,
            new Dictionary<string, string> { ["target"] = "toggle" }));

        Assert.True(toSpeakers.Success);
        Assert.Equal("dev-1", audioDevices.CurrentDefaultId);
        Assert.Equal("Altoparlanti (Echo Dot-7AW)", audioDevices.GetDefaultPlaybackDevice()?.Name);
    }

    private CommandDispatcher CreateDispatcher(FakeAudioDeviceService audioDevices)
    {
        var configService = new DeckConfigurationService(ConfigPath);
        var audioOutput = new AudioOutputService(audioDevices, configService);
        return new CommandDispatcher([new SwitchAudioCommandHandler(audioOutput)]);
    }

    private sealed class FakeAudioDeviceService(IReadOnlyList<AudioDeviceInfo> devices) : IAudioDeviceService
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
            errorMessage = null;
            return true;
        }
    }
}
