using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Hubs;

/// <summary>
/// SignalR hub for Deck clients. Connections are authorized by <c>PairingTokenMiddleware</c>.
/// </summary>
public sealed class DeckHub(
    CommandDispatcher dispatcher,
    DeckProfileService profileService,
    DeckConfigurationService configuration) : Hub<IDeckHubClient>
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.DeckStateChanged(profileService.GetCurrentState());
        await base.OnConnectedAsync();
    }

    public Task<DeckState> GetDeckState() =>
        Task.FromResult(profileService.GetCurrentState());

    public async Task<CommandResult> ExecuteCommand(CommandRequest request)
    {
        var result = await dispatcher.DispatchAsync(request, Context.ConnectionAborted);
        var target = result.Action == ActionType.FullReset ? Clients.All : Clients.Caller;
        await target.CommandExecuted(result);
        return result;
    }

    public Task<CommandResult> Clean() =>
        ExecuteCommand(new CommandRequest(ActionType.Clean));

    public Task<CommandResult> FullReset() =>
        ExecuteCommand(new CommandRequest(ActionType.FullReset));

    public async Task<DeckState> SetMode(string modeId) =>
        await profileService.TrySetActiveModeAsync(modeId, Context.ConnectionAborted)
        ?? throw new HubException($"Unknown Mode '{modeId}'.");

    public DeckConfiguration GetConfiguration() => configuration.Current;

    public DeckConfiguration UpdateConfiguration(DeckConfiguration update) =>
        configuration.TryUpdate(update) is { } error
            ? throw new HubException(error)
            : configuration.Current;
}
