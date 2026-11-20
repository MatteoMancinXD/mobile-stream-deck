using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

/// <summary>
/// Handles <see cref="ActionType.SetMode"/> commands by switching the single active Mode.
/// </summary>
public sealed class SetModeCommandHandler(DeckProfileService profiles) : ICommandHandler
{
    public IReadOnlyCollection<ActionType> SupportedActions { get; } = [ActionType.SetMode];

    public async Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        if (request.Parameters is null ||
            !request.Parameters.TryGetValue("modeId", out var modeId) ||
            string.IsNullOrWhiteSpace(modeId))
        {
            return CommandResult.Fail(commandId, request.Action, "MISSING_PARAMETER", "Parameter 'modeId' is required.");
        }

        var state = await profiles.TrySetActiveModeAsync(modeId, cancellationToken);
        return state is null
            ? CommandResult.Fail(commandId, request.Action, "UNKNOWN_MODE", $"Unknown Mode '{modeId}'.")
            : CommandResult.Ok(commandId, request.Action, $"Active Mode: {state.ActiveModeId}");
    }
}
