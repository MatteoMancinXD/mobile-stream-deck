using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

public sealed class SystemCommandHandler(ISystemActions systemActions) : ICommandHandler
{
    public IReadOnlyCollection<ActionType> SupportedActions { get; } =
    [
        ActionType.LockScreen,
        ActionType.SleepPc,
        ActionType.RestartPc,
        ActionType.ShutdownPc,
        ActionType.GetSystemStats
    ];

    public Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        return Task.FromResult(request.Action switch
        {
            ActionType.LockScreen => ExecutePowerAction(
                request.Action, commandId, systemActions.LockWorkStation,
                "Workstation locked.", "LOCK_FAILED", "LockWorkStation failed or is unsupported."),
            ActionType.SleepPc => ExecutePowerAction(
                request.Action, commandId, systemActions.Sleep,
                "PC entering sleep mode.", "SLEEP_FAILED", "Sleep failed or is unsupported."),
            ActionType.RestartPc => ExecutePowerAction(
                request.Action, commandId, systemActions.Restart,
                "PC restart initiated.", "RESTART_FAILED", "Restart failed or is unsupported."),
            ActionType.ShutdownPc => ExecutePowerAction(
                request.Action, commandId, systemActions.Shutdown,
                "PC shutdown initiated.", "SHUTDOWN_FAILED", "Shutdown failed or is unsupported."),
            _ => BuildStatsResult(request.Action, commandId)
        });
    }

    private static CommandResult ExecutePowerAction(
        ActionType action,
        string commandId,
        Func<bool> operation,
        string successMessage,
        string errorCode,
        string failureMessage) =>
        operation()
            ? CommandResult.Ok(commandId, action, successMessage)
            : CommandResult.Fail(commandId, action, errorCode, failureMessage);

    private CommandResult BuildStatsResult(ActionType action, string commandId)
    {
        var stats = systemActions.GetStats();
        var data = new Dictionary<string, object?>
        {
            ["machineName"] = stats.MachineName,
            ["agentMemoryMb"] = stats.WorkingSetMb,
            ["processorCount"] = stats.ProcessorCount,
            ["uptimeMinutes"] = Math.Round(stats.Uptime.TotalMinutes, 1)
        };

        return CommandResult.Ok(
            commandId,
            action,
            $"System stats for {stats.MachineName}",
            data);
    }
}
