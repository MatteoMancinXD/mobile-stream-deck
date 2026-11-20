using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

public sealed class SystemCommandHandler(ISystemActions systemActions) : ICommandHandler
{
    public IReadOnlyCollection<ActionType> SupportedActions { get; } =
        [ActionType.LockScreen, ActionType.GetSystemStats];

    public Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        if (request.Action == ActionType.LockScreen)
        {
            var locked = systemActions.LockWorkStation();
            return Task.FromResult(locked
                ? CommandResult.Ok(commandId, request.Action, "Workstation locked.")
                : CommandResult.Fail(commandId, request.Action, "LOCK_FAILED", "LockWorkStation failed or is unsupported."));
        }

        var stats = systemActions.GetStats();
        var data = new Dictionary<string, object?>
        {
            ["machineName"] = stats.MachineName,
            ["agentMemoryMb"] = stats.WorkingSetMb,
            ["processorCount"] = stats.ProcessorCount,
            ["uptimeMinutes"] = Math.Round(stats.Uptime.TotalMinutes, 1)
        };

        return Task.FromResult(CommandResult.Ok(
            commandId,
            request.Action,
            $"System stats for {stats.MachineName}",
            data));
    }
}
