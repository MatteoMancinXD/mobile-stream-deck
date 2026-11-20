using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

public interface ICommandHandler
{
    IReadOnlyCollection<ActionType> SupportedActions { get; }
    Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken);
}

public sealed class CommandDispatcher
{
    private readonly Dictionary<ActionType, ICommandHandler> _handlers = new();

    public CommandDispatcher(IEnumerable<ICommandHandler> handlers)
    {
        foreach (var handler in handlers)
        {
            foreach (var action in handler.SupportedActions)
            {
                _handlers[action] = handler;
            }
        }
    }

    public async Task<CommandResult> DispatchAsync(CommandRequest request, CancellationToken cancellationToken = default)
    {
        var commandId = request.ResolveCommandId();

        if (!_handlers.TryGetValue(request.Action, out var handler))
        {
            return CommandResult.Fail(
                commandId,
                request.Action,
                "UNSUPPORTED_ACTION",
                $"No handler registered for action '{request.Action}'.");
        }

        try
        {
            return await handler.HandleAsync(request, commandId, cancellationToken);
        }
        catch (Exception ex)
        {
            return CommandResult.Fail(
                commandId,
                request.Action,
                "EXECUTION_ERROR",
                ex.Message);
        }
    }
}
