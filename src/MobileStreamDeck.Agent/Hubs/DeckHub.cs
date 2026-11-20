using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Hubs;

public sealed class DeckHub(
    CommandDispatcher dispatcher,
    DeckProfileService profileService) : Hub<IDeckHubClient>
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
        if (request.Action == ActionType.SetModes)
        {
            var modeIds = request.Parameters is not null &&
                          request.Parameters.TryGetValue("modeIds", out var rawModes)
                ? rawModes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [];

            var (state, _) = await profileService.SetActiveModesAsync(modeIds, dispatcher, Context.ConnectionAborted);
            await Clients.All.DeckStateChanged(state);

            var modeResult = CommandResult.Ok(
                request.ResolveCommandId(),
                ActionType.SetModes,
                $"Active modes: {(state.ActiveModeIds.Count == 0 ? "none" : string.Join(", ", state.ActiveModeIds))}");

            await Clients.Caller.CommandExecuted(modeResult);
            return modeResult;
        }

        var result = await dispatcher.DispatchAsync(request, Context.ConnectionAborted);
        await Clients.Caller.CommandExecuted(result);
        return result;
    }

    public async Task<DeckState> SetActiveModes(string[] modeIds)
    {
        var (state, activationResults) = await profileService.SetActiveModesAsync(
            modeIds,
            dispatcher,
            Context.ConnectionAborted);

        foreach (var result in activationResults)
        {
            await Clients.Caller.CommandExecuted(result);
        }

        await Clients.All.DeckStateChanged(state);
        return state;
    }
}
