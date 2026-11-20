using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

/// <summary>
/// Handles <see cref="ActionType.Clean"/> by running deterministic memory trimming and clutter cleanup.
/// </summary>
public sealed class CleanCommandHandler(CleanService cleanService) : ICommandHandler
{
    public IReadOnlyCollection<ActionType> SupportedActions { get; } = [ActionType.Clean];

    public Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        var summary = cleanService.Execute(cancellationToken);
        var data = new Dictionary<string, object?>
        {
            ["trimmedProcesses"] = summary.TrimmedProcesses,
            ["closedProcesses"] = summary.ClosedProcesses,
            ["skippedProtectedProcesses"] = summary.SkippedProtectedProcesses
        };

        var message = $"Clean completed: trimmed {summary.TrimmedProcesses.Count}, closed {summary.ClosedProcesses.Count}, protected {summary.SkippedProtectedProcesses.Count}.";
        return Task.FromResult(CommandResult.Ok(commandId, request.Action, message, data));
    }
}
