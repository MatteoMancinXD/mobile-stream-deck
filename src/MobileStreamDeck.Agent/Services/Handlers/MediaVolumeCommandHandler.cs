using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

public sealed class MediaVolumeCommandHandler(IInputSender inputSender) : ICommandHandler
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

    public Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        var (vk, label) = KeyMap[request.Action];
        inputSender.SendKeyTap(vk);
        return Task.FromResult(CommandResult.Ok(commandId, request.Action, label));
    }
}
