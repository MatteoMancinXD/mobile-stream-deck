using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

/// <summary>
/// Handles <see cref="ActionType.FullReset"/> (CHIUDI TUTTO) by gracefully closing all user
/// desktop applications, restoring default audio, running Clean, and returning the Deck to Idle.
/// </summary>
public sealed class FullResetCommandHandler(DeckProfileService profiles) : ICommandHandler
{
    public IReadOnlyCollection<ActionType> SupportedActions { get; } = [ActionType.FullReset];

    public async Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        var summary = await profiles.FullResetAsync(cancellationToken);
        var data = new Dictionary<string, object?>
        {
            ["activeModeId"] = summary.State.ActiveModeId,
            ["closedProcesses"] = summary.ClosedProcesses,
            ["explorerWindowsClosed"] = summary.ExplorerWindowsClosed,
            ["audioRestored"] = summary.AudioRestored,
            ["trimmedProcesses"] = summary.CleanSummary.TrimmedProcesses,
            ["cleanClosedProcesses"] = summary.CleanSummary.ClosedProcesses
        };

        var message = $"Full Reset completed: closed {summary.ClosedProcesses.Count} app(s), {summary.ExplorerWindowsClosed} Explorer window(s), Deck is now {summary.State.ActiveModeId}.";
        return CommandResult.Ok(commandId, request.Action, message, data);
    }
}
