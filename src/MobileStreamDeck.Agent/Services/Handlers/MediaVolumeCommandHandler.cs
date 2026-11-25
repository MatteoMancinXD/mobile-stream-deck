using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

public sealed class MediaVolumeCommandHandler(
    IInputSender inputSender,
    DeckProfileService? profileService = null,
    IAudioVolumeService? audioVolume = null) : ICommandHandler
{
    private static readonly Dictionary<ActionType, (ushort VirtualKey, string Label)> KeyMap = new()
    {
        [ActionType.VolumeMute] = (0xAD, "Volume Mute toggled"),
        [ActionType.VolumeDown] = (0xAE, "Volume decreased"),
        [ActionType.VolumeUp] = (0xAF, "Volume increased"),
        [ActionType.MediaNext] = (0xB0, "Media next track"),
        [ActionType.MediaPrevious] = (0xB1, "Media previous track"),
        [ActionType.MediaPlayPause] = (0xB3, "Media play/pause toggled")
    };

    public IReadOnlyCollection<ActionType> SupportedActions => KeyMap.Keys;

    public async Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        if (request.Action == ActionType.VolumeMute && audioVolume is not null)
        {
            if (!audioVolume.TryToggleMute(out var updatedVolume, out var errorMessage))
            {
                return CommandResult.Fail(
                    commandId,
                    request.Action,
                    "MUTE_TOGGLE_FAILED",
                    errorMessage ?? "Failed to toggle mute state.");
            }

            if (profileService is not null)
            {
                await profileService.NotifyStateChangedAsync(cancellationToken);
            }

            var isMuted = updatedVolume?.IsMuted ?? false;
            var data = new Dictionary<string, object?>
            {
                ["volumePercent"] = updatedVolume?.VolumePercent,
                ["isMuted"] = isMuted
            };
            return CommandResult.Ok(
                commandId,
                request.Action,
                isMuted ? "Volume muted." : "Volume unmuted.",
                data);
        }

        var (vk, label) = KeyMap[request.Action];
        inputSender.SendKeyTap(vk);

        if (profileService is not null &&
            request.Action is ActionType.VolumeMute or ActionType.VolumeDown or ActionType.VolumeUp)
        {
            await profileService.NotifyStateChangedAsync(cancellationToken);
        }

        return CommandResult.Ok(commandId, request.Action, label);
    }
}
