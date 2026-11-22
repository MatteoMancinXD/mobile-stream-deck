using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

/// <summary>
/// Handles <see cref="ActionType.SwitchAudio"/> commands by switching the default Windows playback device.
/// </summary>
public sealed class SwitchAudioCommandHandler(
    AudioOutputService audioOutput,
    DeckProfileService? profileService = null) : ICommandHandler
{
    public IReadOnlyCollection<ActionType> SupportedActions { get; } = [ActionType.SwitchAudio];

    public async Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        string? target = null;
        if (request.Parameters is not null)
        {
            if (!request.Parameters.TryGetValue("target", out target))
            {
                request.Parameters.TryGetValue("device", out target);
            }
        }

        var outcome = audioOutput.SwitchTo(target);
        if (!outcome.Success)
        {
            return CommandResult.Fail(
                commandId,
                request.Action,
                outcome.ErrorCode ?? "AUDIO_SWITCH_FAILED",
                outcome.Message);
        }

        if (profileService is not null)
        {
            await profileService.NotifyStateChangedAsync(cancellationToken);
        }

        var data = new Dictionary<string, object?>
        {
            ["deviceId"] = outcome.ActiveDevice?.Id,
            ["deviceName"] = outcome.ActiveDevice?.Name
        };

        return CommandResult.Ok(commandId, request.Action, outcome.Message, data);
    }
}
