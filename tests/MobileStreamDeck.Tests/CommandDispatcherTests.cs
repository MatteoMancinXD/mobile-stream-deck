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

    [Theory]
    [InlineData(ActionType.SleepPc, "sleep")]
    [InlineData(ActionType.RestartPc, "restart")]
    [InlineData(ActionType.ShutdownPc, "shutdown")]
    public async Task PowerActions_WhenSucceeded_InvokeSystemActionsAndReturnOk(ActionType action, string expectedCall)
    {
        var system = new FakeSystemActions();
        var dispatcher = CreateDispatcher(system: system);

        var result = await dispatcher.DispatchAsync(new CommandRequest(action));

        Assert.True(result.Success);
        Assert.Equal(action, result.Action);
        Assert.Equal([expectedCall], system.Calls);
    }

    [Theory]
    [InlineData(ActionType.SleepPc, "SLEEP_FAILED")]
    [InlineData(ActionType.RestartPc, "RESTART_FAILED")]
    [InlineData(ActionType.ShutdownPc, "SHUTDOWN_FAILED")]
    public async Task PowerActions_WhenFailed_ReturnStructuredErrorCode(ActionType action, string expectedErrorCode)
    {
        var system = new FakeSystemActions { ShouldSucceed = false };
        var dispatcher = CreateDispatcher(system: system);

        var result = await dispatcher.DispatchAsync(new CommandRequest(action));

        Assert.False(result.Success);
        Assert.Equal(action, result.Action);
        Assert.Equal(expectedErrorCode, result.ErrorCode);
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
        public bool ShouldSucceed { get; init; } = true;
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

        public SystemStatsSnapshot GetStats() =>
            new("TEST-PC", 42.5, 8, TimeSpan.FromMinutes(120));
    }
}
