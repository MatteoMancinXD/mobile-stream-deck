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
/// Represents a composable mode/profile layer (e.g., Gaming, Dev, Studio)
/// that can run startup actions and contribute buttons to the active deck.
/// </summary>
public sealed record DeckMode(
    string Id,
    string Name,
    string Icon,
    string? Description = null,
    IReadOnlyList<CommandRequest>? OnActivateActions = null,
    IReadOnlyList<DeckButton>? Buttons = null);

/// <summary>
/// Lightweight summary of a mode and whether it is currently active.
/// </summary>
public sealed record DeckModeSummary(
    string Id,
    string Name,
    string Icon,
    string? Description,
    bool IsActive);

/// <summary>
/// Snapshot of the current deck state sent to connected clients.
/// </summary>
public sealed record DeckState(
    IReadOnlyList<string> ActiveModeIds,
    IReadOnlyList<DeckModeSummary> AvailableModes,
    IReadOnlyList<DeckButton> Buttons,
    DateTimeOffset UpdatedAt);
