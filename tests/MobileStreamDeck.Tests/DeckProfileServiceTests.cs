using Microsoft.Extensions.DependencyInjection;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Tests;

public sealed class DeckProfileServiceTests
{
    [Fact]
    public void DiResolution_UsesDefaultCatalog_WithModesAndBaseButtons()
    {
        var services = new ServiceCollection();
        services.AddSingleton<DeckProfileService>();
        using var provider = services.BuildServiceProvider();

        var service = provider.GetRequiredService<DeckProfileService>();
        var state = service.GetCurrentState();

        Assert.Equal(3, state.AvailableModes.Count);
        Assert.Contains(state.AvailableModes, m => m.Id == "dev");
        Assert.Contains(state.AvailableModes, m => m.Id == "gaming");
        Assert.Contains(state.AvailableModes, m => m.Id == "studio");
        Assert.NotEmpty(state.Buttons);
        Assert.Contains(state.Buttons, b => b.Id == "vol-up");
        Assert.Contains(state.Buttons, b => b.Id == "sys-stats");
    }

    [Fact]
    public async Task SetActiveModes_CombinesButtonsAndRunsStartupActionsOnlyForNewModes()
    {
        var launcher = new RecordingLauncher();
        var dispatcher = new CommandDispatcher([new LaunchAppCommandHandler(launcher)]);
        var service = new DeckProfileService();

        // 1. Activate "dev" -> should launch vscode and terminal
        var (state1, results1) = await service.SetActiveModesAsync(["dev"], dispatcher);

        Assert.Equal(["dev"], state1.ActiveModeIds);
        Assert.Equal(2, results1.Count);
        Assert.Contains(state1.Buttons, b => b.Id == "dev-vscode");
        Assert.DoesNotContain(state1.Buttons, b => b.Id == "studio-notes");

        // 2. Combine "dev" + "studio" -> should only run studio's startup action (spotify), not re-run dev
        launcher.Started.Clear();
        var (state2, results2) = await service.SetActiveModesAsync(["dev", "studio"], dispatcher);

        Assert.Equal(["dev", "studio"], state2.ActiveModeIds);
        Assert.Single(results2);
        Assert.Equal(["spotify:"], launcher.Started);
        Assert.Contains(state2.Buttons, b => b.Id == "dev-vscode");
        Assert.Contains(state2.Buttons, b => b.Id == "studio-notes");
    }

    private sealed class RecordingLauncher : IProcessLauncher
    {
        public List<string> Started { get; } = [];

        public bool Start(string fileName, string? arguments = null, bool useShellExecute = true)
        {
            Started.Add(fileName);
            return true;
        }
    }
}
