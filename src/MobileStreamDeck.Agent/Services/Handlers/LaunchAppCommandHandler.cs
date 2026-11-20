using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

public sealed class LaunchAppCommandHandler(IProcessLauncher processLauncher) : ICommandHandler
{
    private static readonly Dictionary<string, (string FileName, string? Args)> KnownApps =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["spotify"] = ("spotify:", null),
            ["vscode"] = ("code", null),
            ["terminal"] = ("wt", null),
            ["notepad"] = ("notepad.exe", null),
            ["calculator"] = ("calc.exe", null),
            ["browser"] = ("https://www.google.com", null),
            ["discord"] = ("discord:", null)
        };

    public IReadOnlyCollection<ActionType> SupportedActions { get; } =
        [ActionType.LaunchApp, ActionType.RunScript];

    public Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        if (request.Parameters is null ||
            !request.Parameters.TryGetValue("target", out var target) ||
            string.IsNullOrWhiteSpace(target))
        {
            return Task.FromResult(CommandResult.Fail(
                commandId,
                request.Action,
                "MISSING_PARAMETER",
                "Parameter 'target' is required."));
        }

        if (request.Action == ActionType.LaunchApp && KnownApps.TryGetValue(target, out var app))
        {
            var started = processLauncher.Start(app.FileName, app.Args, useShellExecute: true);
            return Task.FromResult(started
                ? CommandResult.Ok(commandId, request.Action, $"Launched '{target}'.")
                : CommandResult.Fail(commandId, request.Action, "LAUNCH_FAILED", $"Could not launch '{target}'."));
        }

        request.Parameters.TryGetValue("args", out var args);
        var launched = processLauncher.Start(target, args, useShellExecute: true);
        return Task.FromResult(launched
            ? CommandResult.Ok(commandId, request.Action, $"Started '{target}'.")
            : CommandResult.Fail(commandId, request.Action, "LAUNCH_FAILED", $"Could not start '{target}'."));
    }
}
