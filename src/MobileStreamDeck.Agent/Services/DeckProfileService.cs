using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Manages base buttons, composable modes (Gaming, Dev, Studio), and computes the active <see cref="DeckState"/>.
/// </summary>
public sealed class DeckProfileService
{
    private readonly object _sync = new();
    private readonly IReadOnlyList<DeckButton> _baseButtons;
    private readonly IReadOnlyDictionary<string, DeckMode> _modes;
    private readonly List<string> _activeModeIds = [];

    public DeckProfileService()
        : this(DefaultDeckCatalog.CreateBaseButtons(), DefaultDeckCatalog.CreateModes())
    {
    }

    private DeckProfileService(IEnumerable<DeckButton> baseButtons, IEnumerable<DeckMode> modes)
    {
        _baseButtons = baseButtons.ToList();
        _modes = modes.ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
    }

    public static DeckProfileService CreateCustom(IEnumerable<DeckButton> baseButtons, IEnumerable<DeckMode> modes) =>
        new(baseButtons, modes);

    public DeckState GetCurrentState()
    {
        lock (_sync)
        {
            return BuildStateLocked();
        }
    }

    public async Task<(DeckState State, IReadOnlyList<CommandResult> ActivationResults)> SetActiveModesAsync(
        IEnumerable<string> modeIds,
        CommandDispatcher dispatcher,
        CancellationToken cancellationToken = default)
    {
        List<CommandRequest> actionsToRun = [];

        lock (_sync)
        {
            var normalized = modeIds
                .Where(id => _modes.ContainsKey(id))
                .Select(id => _modes[id].Id)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var newlyActivated = normalized
                .Where(id => !_activeModeIds.Contains(id, StringComparer.OrdinalIgnoreCase))
                .ToList();

            _activeModeIds.Clear();
            _activeModeIds.AddRange(normalized);

            foreach (var modeId in newlyActivated)
            {
                var mode = _modes[modeId];
                if (mode.OnActivateActions is { Count: > 0 })
                {
                    actionsToRun.AddRange(mode.OnActivateActions);
                }
            }
        }

        var results = new List<CommandResult>(actionsToRun.Count);
        foreach (var action in actionsToRun)
        {
            results.Add(await dispatcher.DispatchAsync(action, cancellationToken));
        }

        lock (_sync)
        {
            return (BuildStateLocked(), results);
        }
    }

    private DeckState BuildStateLocked()
    {
        var merged = new Dictionary<string, DeckButton>(StringComparer.OrdinalIgnoreCase);

        foreach (var button in _baseButtons)
        {
            merged[button.Id] = button;
        }

        foreach (var modeId in _activeModeIds)
        {
            if (_modes.TryGetValue(modeId, out var mode) && mode.Buttons is not null)
            {
                foreach (var button in mode.Buttons)
                {
                    merged[button.Id] = button;
                }
            }
        }

        var orderedButtons = merged.Values
            .OrderBy(b => b.Order)
            .ThenBy(b => b.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var summaries = _modes.Values
            .Select(m => new DeckModeSummary(
                m.Id,
                m.Name,
                m.Icon,
                m.Description,
                _activeModeIds.Contains(m.Id, StringComparer.OrdinalIgnoreCase)))
            .ToList();

        return new DeckState(
            _activeModeIds.ToList(),
            summaries,
            orderedButtons,
            DateTimeOffset.UtcNow);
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
        new("sys-stats", "System Stats", "monitoring", new CommandRequest(ActionType.GetSystemStats), Order: 90, Category: "System", AccentColorHex: "#A855F7"),
        new("sys-lock", "Lock PC", "lock", new CommandRequest(ActionType.LockScreen), Order: 99, Category: "System", AccentColorHex: "#EF4444")
    ];

    public static IReadOnlyList<DeckMode> CreateModes() =>
    [
        new(
            Id: "dev",
            Name: "Dev",
            Icon: "code",
            Description: "Workspace di sviluppo: VS Code, Terminale e shortcut rapidi",
            OnActivateActions:
            [
                new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "vscode" }),
                new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "terminal" })
            ],
            Buttons:
            [
                new("dev-vscode", "VS Code", "code", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "vscode" }), Order: 20, Category: "Dev", AccentColorHex: "#3B82F6"),
                new("dev-terminal", "Terminal", "terminal", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "terminal" }), Order: 21, Category: "Dev", AccentColorHex: "#3B82F6"),
                new("dev-mic-mute", "Mic Mute", "mic_off", new CommandRequest(ActionType.KeyCombo, new Dictionary<string, string> { ["keys"] = "CTRL+SHIFT+M" }), Order: 22, Category: "Dev", AccentColorHex: "#F59E0B")
            ]),
        new(
            Id: "gaming",
            Name: "Gaming",
            Icon: "sports_esports",
            Description: "Setup Gaming: Discord, Spotify e controlli rapidi in-game",
            OnActivateActions:
            [
                new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "discord" })
            ],
            Buttons:
            [
                new("game-discord", "Discord", "chat", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "discord" }), Order: 30, Category: "Gaming", AccentColorHex: "#6366F1"),
                new("game-spotify", "Spotify", "music_note", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "spotify" }), Order: 31, Category: "Gaming", AccentColorHex: "#22C55E"),
                new("game-overlay", "Game Bar", "videogame_asset", new CommandRequest(ActionType.KeyCombo, new Dictionary<string, string> { ["keys"] = "WIN+G" }), Order: 32, Category: "Gaming", AccentColorHex: "#6366F1")
            ]),
        new(
            Id: "studio",
            Name: "Studio",
            Icon: "school",
            Description: "Modalità Studio: focus, musica e appunti",
            OnActivateActions:
            [
                new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "spotify" })
            ],
            Buttons:
            [
                new("studio-notes", "Notes", "edit_note", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "notepad" }), Order: 40, Category: "Studio", AccentColorHex: "#14B8A6"),
                new("studio-calc", "Calculator", "calculate", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "calculator" }), Order: 41, Category: "Studio", AccentColorHex: "#14B8A6"),
                new("studio-desktop", "Show Desktop", "desktop_windows", new CommandRequest(ActionType.KeyCombo, new Dictionary<string, string> { ["keys"] = "WIN+D" }), Order: 42, Category: "Studio", AccentColorHex: "#14B8A6")
            ])
    ];
}
