namespace MobileStreamDeck.Contracts;

/// <summary>
/// Represents a single interactive button displayed on the mobile deck.
/// </summary>
public sealed record DeckButton(
    string Id,
    string Label,
    string Icon,
    CommandRequest Command,
    int Order = 0,
    string? Category = null,
    string? AccentColorHex = null);

/// <summary>
/// Lightweight summary of a Mode and whether it is the currently active one.
/// </summary>
public sealed record DeckModeSummary(
    string Id,
    string Name,
    string Icon,
    string? Description,
    bool IsActive);

/// <summary>
/// Summary of an active Windows audio playback device.
/// </summary>
public sealed record AudioDeviceInfo(
    string Id,
    string Name,
    bool IsDefault);

/// <summary>
/// Snapshot of the current deck state sent to connected clients.
/// Exactly one Mode is active at a time; <see cref="DeckModeIds.Idle"/> when none is (ADR-0003).
/// </summary>
public sealed record DeckState(
    string ActiveModeId,
    IReadOnlyList<DeckModeSummary> AvailableModes,
    IReadOnlyList<DeckButton> Buttons,
    DateTimeOffset UpdatedAt,
    AudioDeviceInfo? ActiveAudioDevice = null,
    int? VolumePercent = null,
    bool IsMuted = false);

/// <summary>
/// Request to make <paramref name="ModeId"/> the single active Mode (use <see cref="DeckModeIds.Idle"/> to leave all Modes).
/// </summary>
public sealed record SetModeRequest(string ModeId);
