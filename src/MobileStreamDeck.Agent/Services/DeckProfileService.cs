using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Tracks the single active Mode (ADR-0003), computes the <see cref="DeckState"/> from the
/// Deck Configuration's Mode definitions and broadcasts every change to connected clients.
/// </summary>
public sealed class DeckProfileService(
    DeckConfigurationService configuration,
    IHubContext<DeckHub, IDeckHubClient> hub,
    IAudioDeviceService? audioDevices = null)
{
    private static readonly DeckModeSummary IdleSummary =
        new(DeckModeIds.Idle, "Idle", "power_settings_new", "Nessuna Mode attiva", IsActive: false);

    private static readonly IReadOnlyList<DeckButton> BaseButtons = DefaultDeckCatalog.CreateBaseButtons();
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<DeckButton>> ModeButtons = DefaultDeckCatalog.CreateModeButtons();

    private readonly object _sync = new();
    private string _activeModeId = DeckModeIds.Idle;

    public DeckState GetCurrentState()
    {
        lock (_sync)
        {
            return BuildStateLocked();
        }
    }

    /// <summary>
    /// Makes <paramref name="modeId"/> the only active Mode and broadcasts the new state.
    /// </summary>
    /// <returns>The new state, or <c>null</c> when <paramref name="modeId"/> is not a known Mode.</returns>
    public async Task<DeckState?> TrySetActiveModeAsync(string modeId, CancellationToken cancellationToken = default)
    {
        var canonicalId = ResolveModeId(modeId);
        if (canonicalId is null)
        {
            return null;
        }

        DeckState state;
        lock (_sync)
        {
            _activeModeId = canonicalId;
            state = BuildStateLocked();
        }

        await hub.Clients.All.DeckStateChanged(state);
        return state;
    }

    public Task NotifyStateChangedAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return hub.Clients.All.DeckStateChanged(GetCurrentState());
    }

    private string? ResolveModeId(string modeId)
    {
        if (string.Equals(modeId, DeckModeIds.Idle, StringComparison.OrdinalIgnoreCase))
        {
            return DeckModeIds.Idle;
        }

        return configuration.Current.Modes
            .FirstOrDefault(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase))
            ?.Id;
    }

    private DeckState BuildStateLocked()
    {
        var buttons = ModeButtons.TryGetValue(_activeModeId, out var modeButtons)
            ? BaseButtons.Concat(modeButtons)
            : BaseButtons;

        var modes = configuration.Current.Modes
            .Select(m => new DeckModeSummary(m.Id, m.Name, m.Icon, m.Description, IsActive: false))
            .Prepend(IdleSummary)
            .Select(m => m with { IsActive = string.Equals(m.Id, _activeModeId, StringComparison.OrdinalIgnoreCase) })
            .ToList();

        return new DeckState(
            _activeModeId,
            modes,
            buttons.OrderBy(b => b.Order).ThenBy(b => b.Label, StringComparer.OrdinalIgnoreCase).ToList(),
            DateTimeOffset.UtcNow,
            SafeGetActiveAudioDevice());
    }

    private AudioDeviceInfo? SafeGetActiveAudioDevice()
    {
        try
        {
            return audioDevices?.GetDefaultPlaybackDevice();
        }
        catch
        {
            return null;
        }
    }
}

internal static class DefaultDeckCatalog
{
    public static IReadOnlyList<DeckButton> CreateBaseButtons() =>
    [
        new("vol-up", "Volume +", "volume_up", new CommandRequest(ActionType.VolumeUp), Order: 1, Category: "Media", AccentColorHex: "#38BDF8"),
        new("vol-down", "Volume -", "volume_down", new CommandRequest(ActionType.VolumeDown), Order: 2, Category: "Media", AccentColorHex: "#38BDF8"),
        new("vol-mute", "Mute", "volume_off", new CommandRequest(ActionType.VolumeMute), Order: 3, Category: "Media", AccentColorHex: "#F43F5E"),
        new("media-play", "Play / Pause", "play_pause", new CommandRequest(ActionType.MediaPlayPause), Order: 4, Category: "Media", AccentColorHex: "#10B981"),
        new("media-next", "Next Track", "skip_next", new CommandRequest(ActionType.MediaNext), Order: 5, Category: "Media", AccentColorHex: "#10B981"),
        new("sys-clean", "Clean", "cleaning_services", new CommandRequest(ActionType.Clean), Order: 80, Category: "System", AccentColorHex: "#10B981"),
        new("sys-stats", "System Stats", "monitoring", new CommandRequest(ActionType.GetSystemStats), Order: 90, Category: "System", AccentColorHex: "#A855F7"),
        new("sys-lock", "Lock PC", "lock", new CommandRequest(ActionType.LockScreen), Order: 99, Category: "System", AccentColorHex: "#EF4444")
    ];

    /// <summary>
    /// Mode-specific quick-action buttons shown only while that Mode is active.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<DeckButton>> CreateModeButtons() =>
        new Dictionary<string, IReadOnlyList<DeckButton>>(StringComparer.OrdinalIgnoreCase)
        {
            [DeckModeIds.Dev] =
            [
                new("dev-terminal", "Terminal", "terminal", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "terminal" }), Order: 21, Category: "DEV", AccentColorHex: "#3B82F6"),
                new("dev-mic-mute", "Mic Mute", "mic_off", new CommandRequest(ActionType.KeyCombo, new Dictionary<string, string> { ["keys"] = "CTRL+SHIFT+M" }), Order: 22, Category: "DEV", AccentColorHex: "#F59E0B")
            ],
            [DeckModeIds.Gaming] =
            [
                new("game-discord", "Discord", "chat", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "discord" }), Order: 30, Category: "Gaming", AccentColorHex: "#6366F1"),
                new("game-spotify", "Spotify", "music_note", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "spotify" }), Order: 31, Category: "Gaming", AccentColorHex: "#22C55E"),
                new("game-overlay", "Game Bar", "videogame_asset", new CommandRequest(ActionType.KeyCombo, new Dictionary<string, string> { ["keys"] = "WIN+G" }), Order: 32, Category: "Gaming", AccentColorHex: "#6366F1")
            ],
            [DeckModeIds.Studio] =
            [
                new("studio-notes", "Notes", "edit_note", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "notepad" }), Order: 40, Category: "Studio", AccentColorHex: "#14B8A6"),
                new("studio-calc", "Calculator", "calculate", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "calculator" }), Order: 41, Category: "Studio", AccentColorHex: "#14B8A6"),
                new("studio-desktop", "Show Desktop", "desktop_windows", new CommandRequest(ActionType.KeyCombo, new Dictionary<string, string> { ["keys"] = "WIN+D" }), Order: 42, Category: "Studio", AccentColorHex: "#14B8A6")
            ]
        };
}
