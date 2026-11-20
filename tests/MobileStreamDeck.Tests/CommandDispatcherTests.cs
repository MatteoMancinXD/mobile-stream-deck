using System.Text.Json;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

public sealed class CommandDispatcherTests
{
    private static CommandDispatcher CreateDispatcher(
        FakeInputSender? input = null,
        FakeProcessLauncher? launcher = null,
        FakeSystemActions? system = null)
    {
        input ??= new FakeInputSender();
        launcher ??= new FakeProcessLauncher();
        system ??= new FakeSystemActions();

        return new CommandDispatcher(
        [
            new MediaVolumeCommandHandler(input),
            new KeyComboCommandHandler(input),
            new LaunchAppCommandHandler(launcher),
            new SystemCommandHandler(system)
        ]);
    }

    [Fact]
    public async Task VolumeUp_SendsExpectedVirtualKey()
    {
        var input = new FakeInputSender();
        var dispatcher = CreateDispatcher(input: input);

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.VolumeUp));

        Assert.True(result.Success);
        Assert.Equal([0xAF], input.TappedKeys);
    }

    [Fact]
    public async Task KeyCombo_ParsesModifiersAndKey()
    {
        var input = new FakeInputSender();
        var dispatcher = CreateDispatcher(input: input);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.KeyCombo,
            new Dictionary<string, string> { ["keys"] = "CTRL+SHIFT+M" }));

        Assert.True(result.Success);
        Assert.Single(input.Combos);
        Assert.Equal([(ushort)0x11, (ushort)0x10, (ushort)'M'], input.Combos[0]);
    }

    [Fact]
    public async Task LaunchApp_KnownAlias_StartsMappedTarget()
    {
        var launcher = new FakeProcessLauncher();
        var dispatcher = CreateDispatcher(launcher: launcher);

        var result = await dispatcher.DispatchAsync(new CommandRequest(
            ActionType.LaunchApp,
            new Dictionary<string, string> { ["target"] = "vscode" }));

        Assert.True(result.Success);
        Assert.Equal([("code", (string?)null)], launcher.Started);
    }

    [Fact]
    public async Task GetSystemStats_ReturnsSnapshotData()
    {
        var dispatcher = CreateDispatcher();

        var result = await dispatcher.DispatchAsync(new CommandRequest(ActionType.GetSystemStats));

        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("TEST-PC", result.Data!["machineName"]);
    }

    [Fact]
    public void CommandRequest_SerializesActionAsString()
    {
        var request = new CommandRequest(ActionType.MediaPlayPause);
        var json = JsonSerializer.Serialize(request);

        Assert.Contains("\"MediaPlayPause\"", json);
    }

    private sealed class FakeInputSender : IInputSender
    {
        public List<ushort> TappedKeys { get; } = [];
        public List<IReadOnlyList<ushort>> Combos { get; } = [];

        public void SendKeyTap(ushort virtualKey) => TappedKeys.Add(virtualKey);
        public void SendKeyCombo(IReadOnlyList<ushort> virtualKeys) => Combos.Add(virtualKeys);
    }

    private sealed class FakeProcessLauncher : IProcessLauncher
    {
        public List<(string FileName, string? Args)> Started { get; } = [];

        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true)
        {
            Started.Add((fileName, arguments));
            return true;
        }
    }

    private sealed class FakeSystemActions : ISystemActions
    {
        public bool LockWorkStation() => true;

        public SystemStatsSnapshot GetStats() =>
            new("TEST-PC", 42.5, 8, TimeSpan.FromMinutes(120));
    }
}
