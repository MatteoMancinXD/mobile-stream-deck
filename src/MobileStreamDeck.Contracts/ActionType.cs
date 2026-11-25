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
    /// <summary>Puts the Windows PC to sleep immediately.</summary>
    SleepPc,
    /// <summary>Initiates an immediate Windows PC restart.</summary>
    RestartPc,
    /// <summary>Initiates an immediate Windows PC shutdown.</summary>
    ShutdownPc,
    GetSystemStats,
    /// <summary>Activates a single exclusive Mode; requires the <c>modeId</c> parameter.</summary>
    SetMode,
    /// <summary>Reclaims unused working-set memory and gracefully closes permitted desktop clutter.</summary>
    Clean,
    /// <summary>Switches the Windows default playback audio device; accepts a <c>target</c> device name or preset (<c>default</c> / <c>gaming</c>).</summary>
    SwitchAudio,
    /// <summary>Gracefully closes all user desktop applications (including Safety Whitelist), restores default audio, runs Clean, and returns to Idle.</summary>
    FullReset,
    /// <summary>Sets the Windows default playback master volume to an absolute percentage (0..100); requires the <c>level</c> parameter.</summary>
    SetVolume
}
