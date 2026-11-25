using System.Globalization;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

/// <summary>
/// Handles <see cref="ActionType.SetVolume"/> commands by setting the Windows default playback master volume (0..100).
/// </summary>
public sealed class SetVolumeCommandHandler(
    IAudioVolumeService audioVolume,
    DeckProfileService? profileService = null) : ICommandHandler
{
    public IReadOnlyCollection<ActionType> SupportedActions { get; } = [ActionType.SetVolume];

    public async Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        if (request.Parameters is null ||
            !request.Parameters.TryGetValue("level", out var rawLevel) ||
            string.IsNullOrWhiteSpace(rawLevel))
        {
            return CommandResult.Fail(
                commandId,
                request.Action,
                "MISSING_PARAMETER",
                "Parameter 'level' (0..100) is required.");
        }

        if (!int.TryParse(rawLevel.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var level) ||
            level < 0 ||
            level > 100)
        {
            return CommandResult.Fail(
                commandId,
                request.Action,
                "INVALID_VOLUME_LEVEL",
                $"Parameter 'level' must be an integer between 0 and 100 (received '{rawLevel}').");
        }

        if (!audioVolume.TrySetMasterVolume(level, out var errorMessage))
        {
            return CommandResult.Fail(
                commandId,
                request.Action,
                "SET_VOLUME_FAILED",
                errorMessage ?? "Failed to set master volume.");
        }

        if (profileService is not null)
        {
            await profileService.NotifyStateChangedAsync(cancellationToken);
        }

        var current = audioVolume.GetMasterVolume();
        var effectiveLevel = current?.VolumePercent ?? level;
        var isMuted = current?.IsMuted ?? false;

        var data = new Dictionary<string, object?>
        {
            ["volumePercent"] = effectiveLevel,
            ["isMuted"] = isMuted
        };

        return CommandResult.Ok(commandId, request.Action, $"Volume set to {effectiveLevel}%.", data);
    }
}
