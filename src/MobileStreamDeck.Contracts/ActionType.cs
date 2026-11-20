using System.Text.Json.Serialization;

namespace MobileStreamDeck.Contracts;

/// <summary>
/// Supported actions that the PC agent can execute.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActionType
{
    VolumeUp,
    VolumeDown,
    VolumeMute,
    MediaPlayPause,
    MediaNext,
    MediaPrevious,
    LaunchApp,
    RunScript,
    KeyCombo,
    LockScreen,
    GetSystemStats,
    SetModes
}
