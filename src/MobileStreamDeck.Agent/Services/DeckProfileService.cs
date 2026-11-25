using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Summary of a Full Reset (CHIUDI TUTTO) execution.
/// </summary>
public sealed record FullResetResult(
    IReadOnlyList<string> ClosedProcesses,
    int ExplorerWindowsClosed,
    bool AudioRestored,
    CleanSummary CleanSummary,
    DeckState State);

/// <summary>
/// Tracks the single active Mode (ADR-0003), computes the <see cref="DeckState"/> from the
/// Deck Configuration's Mode definitions and broadcasts every change to connected clients.
/// </summary>
public sealed class DeckProfileService(
    DeckConfigurationService configuration,
    IHubContext<DeckHub, IDeckHubClient> hub,
    IAudioDeviceService? audioDevices = null,
    CleanService? cleanService = null,
    AudioOutputService? audioOutput = null,
    IProcessLauncher? processLauncher = null,
    IWindowProcessService? windowProcesses = null,
    ILogger<DeckProfileService>? logger = null,
    Func<string, bool>? fileExists = null,
    IAudioVolumeService? audioVolume = null)
{
    private readonly Func<string, bool> _fileExists = fileExists ?? File.Exists;
    private static readonly DeckModeSummary IdleSummary =
        new(DeckModeIds.Idle, "Idle", "power_settings_new", "Nessuna Mode attiva", IsActive: false);

    private static readonly Dictionary<string, string> AppLaunchTargets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["discord"] = "discord:",
        ["spotify"] = "spotify:"
    };

    private static readonly Dictionary<string, IReadOnlyList<string>> LauncherProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ubisoft"] = ["upc", "UbisoftConnect"],
        ["steam"] = ["steam"],
        ["epic"] = ["EpicGamesLauncher"]
    };

    private static readonly IReadOnlyList<DeckButton> BaseButtons = DefaultDeckCatalog.CreateBaseButtons();
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<DeckButton>> ModeButtons = DefaultDeckCatalog.CreateModeButtons();

    private readonly object _sync = new();
    private string _activeModeId = DeckModeIds.Idle;
    private string? _activeGamingLauncherId;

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

        var currentConfig = configuration.Current;
        string previousModeId;
        string? previousLauncherId;
        lock (_sync)
        {
            previousModeId = _activeModeId;
            previousLauncherId = _activeGamingLauncherId;
        }

        var outgoingMode = FindMode(currentConfig, previousModeId);
        var incomingMode = FindMode(currentConfig, canonicalId);
        var incomingLauncherId = incomingMode is { UsesGamingLauncher: true }
            ? currentConfig.SelectedGamingLauncherId
            : null;
        var incomingApps = GetRequiredProcessNames(incomingMode, currentConfig, incomingLauncherId);

        if (outgoingMode is not null &&
            !string.Equals(previousModeId, canonicalId, StringComparison.OrdinalIgnoreCase))
        {
            var outgoingApps = GetRequiredProcessNames(outgoingMode, currentConfig, previousLauncherId);
            var whitelist = CleanService.BuildSafetyWhitelist(currentConfig);
            var toClose = outgoingApps
                .Where(app => !incomingApps.Contains(app) && !whitelist.Contains(app))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (windowProcesses is not null && toClose.Count > 0)
            {
                var runningProcesses = windowProcesses.GetRunningProcesses();
                var protectedPids = CleanService.GetProtectedProcessIds(runningProcesses, Environment.ProcessId);
                foreach (var process in runningProcesses)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var normalizedName = CleanService.NormalizeProcessName(process.ProcessName);
                    if (!protectedPids.Contains(process.ProcessId) &&
                        !CleanService.IsAgentProcess(normalizedName) &&
                        process.HasMainWindow &&
                        toClose.Contains(normalizedName))
                    {
                        windowProcesses.CloseMainWindow(process.ProcessId);
                    }
                }
            }
        }

        windowProcesses?.CloseExplorerWindows();

        var leavingGaming =
            string.Equals(previousModeId, DeckModeIds.Gaming, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(canonicalId, DeckModeIds.Gaming, StringComparison.OrdinalIgnoreCase);

        if (leavingGaming)
        {
            audioOutput?.SwitchTo("default");
        }

        cleanService?.Execute(cancellationToken, incomingApps);

        string? launchedLauncherId = null;
        if (incomingMode is not null && processLauncher is not null)
        {
            foreach (var app in incomingMode.Apps)
            {
                var target = ResolveAppTarget(app);
                TryLaunchTarget(processLauncher, target, $"app '{app}'", canonicalId);
            }

            foreach (var url in incomingMode.Urls)
            {
                TryLaunchTarget(processLauncher, url, "URL", canonicalId);
            }

            if (!string.IsNullOrWhiteSpace(incomingMode.SpotifyPlaylistUri))
            {
                TryLaunchTarget(processLauncher, incomingMode.SpotifyPlaylistUri, "Spotify playlist URI", canonicalId);
            }

            if (incomingMode.UsesGamingLauncher)
            {
                var preset = currentConfig.LauncherPresets
                    .FirstOrDefault(p => string.Equals(p.Id, currentConfig.SelectedGamingLauncherId, StringComparison.OrdinalIgnoreCase));
                if (preset is not null)
                {
                    if (TryLaunchTarget(processLauncher, preset.Target, $"Launcher Preset '{preset.Id}'", canonicalId))
                    {
                        launchedLauncherId = preset.Id;
                    }
                }
            }
        }
        else if (incomingMode is { UsesGamingLauncher: true })
        {
            launchedLauncherId = currentConfig.SelectedGamingLauncherId;
        }

        if (string.Equals(canonicalId, DeckModeIds.Gaming, StringComparison.OrdinalIgnoreCase))
        {
            audioOutput?.SwitchTo("gaming");
        }

        DeckState state;
        lock (_sync)
        {
            _activeModeId = canonicalId;
            _activeGamingLauncherId = launchedLauncherId;
            state = BuildStateLocked();
        }

        await hub.Clients.All.DeckStateChanged(state);
        return state;
    }

    /// <summary>
    /// Executes Full Reset (CHIUDI TUTTO): gracefully closes all open user desktop applications
    /// (including Safety Whitelist), closes File Explorer windows, restores default audio output,
    /// runs Clean, and transitions the Deck to Idle.
    /// </summary>
    public async Task<FullResetResult> FullResetAsync(CancellationToken cancellationToken = default)
    {
        var closedProcesses = cleanService?.CloseAllUserWindows(cancellationToken) ?? [];
        var explorerWindowsClosed = windowProcesses?.CloseExplorerWindows() ?? 0;
        var audioResult = audioOutput?.SwitchTo("default");
        var cleanSummary = cleanService?.Execute(cancellationToken)
            ?? new CleanSummary([], [], []);

        DeckState state;
        lock (_sync)
        {
            _activeModeId = DeckModeIds.Idle;
            _activeGamingLauncherId = null;
            state = BuildStateLocked();
        }

        await hub.Clients.All.DeckStateChanged(state);
        return new FullResetResult(
            closedProcesses,
            explorerWindowsClosed,
            audioResult?.Success ?? false,
            cleanSummary,
            state);
    }

    private bool TryLaunchTarget(IProcessLauncher launcher, string target, string description, string modeId)
    {
        try
        {
            var started = launcher.Start(target, useShellExecute: true);
            if (!started)
            {
                logger?.LogError(
                    "Launch returned false for {Description} target '{Target}' during Mode Transition to '{ModeId}'.",
                    description,
                    target,
                    modeId);
            }

            return started;
        }
        catch (Exception ex)
        {
            logger?.LogError(
                ex,
                "Failed to launch {Description} target '{Target}' during Mode Transition to '{ModeId}'.",
                description,
                target,
                modeId);
            return false;
        }
    }

    private string ResolveAppTarget(string app)
    {
        if (AppLaunchTargets.TryGetValue(app, out var mapped))
        {
            return mapped;
        }

        if (string.Equals(app, "antigravity", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveLocalProgramExe("Antigravity", "Antigravity.exe", "antigravity");
        }

        if (string.Equals(app, "antigravity-ide", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(app, "Antigravity IDE", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveLocalProgramExe("Antigravity IDE", "Antigravity IDE.exe", "Antigravity IDE");
        }

        return app;
    }

    private string ResolveLocalProgramExe(string folderName, string exeName, string fallback)
    {
        var localExe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            folderName,
            exeName);
        return _fileExists(localExe) ? localExe : fallback;
    }

    private static ModeDefinition? FindMode(DeckConfiguration config, string modeId) =>
        config.Modes.FirstOrDefault(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase));

    private static HashSet<string> GetRequiredProcessNames(
        ModeDefinition? mode,
        DeckConfiguration config,
        string? launcherId)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (mode is null)
        {
            return names;
        }

        foreach (var app in mode.Apps)
        {
            if (string.Equals(app, "antigravity-ide", StringComparison.OrdinalIgnoreCase))
            {
                names.Add("Antigravity IDE");
                continue;
            }

            var normalized = CleanService.NormalizeProcessName(app);
            if (!string.IsNullOrEmpty(normalized))
            {
                names.Add(normalized);
            }
        }

        if (!string.IsNullOrWhiteSpace(mode.SpotifyPlaylistUri))
        {
            names.Add("spotify");
        }

        if (mode.UsesGamingLauncher && !string.IsNullOrWhiteSpace(launcherId))
        {
            if (LauncherProcessNames.TryGetValue(launcherId, out var knownNames))
            {
                foreach (var name in knownNames)
                {
                    names.Add(name);
                }
            }
            else
            {
                names.Add(CleanService.NormalizeProcessName(launcherId));
                var preset = config.LauncherPresets
                    .FirstOrDefault(p => string.Equals(p.Id, launcherId, StringComparison.OrdinalIgnoreCase));
                if (preset is not null)
                {
                    names.Add(CleanService.NormalizeProcessName(preset.Name));
                }
            }
        }

        return names;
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
        var activeAudio = SafeGetActiveAudioDevice();
        var masterVolume = SafeGetMasterVolume();
        var switchAudioIcon = AudioOutputService.IsMatchingDevice(activeAudio, configuration.Current.GamingAudioDevice)
            ? "headphones"
            : "speaker";

        var buttons = (ModeButtons.TryGetValue(_activeModeId, out var modeButtons)
                ? BaseButtons.Concat(modeButtons)
                : BaseButtons)
            .Select(b => string.Equals(b.Id, "sys-switch-audio", StringComparison.Ordinal)
                ? b with { Icon = switchAudioIcon }
                : b);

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
            activeAudio,
            masterVolume?.VolumePercent,
            masterVolume?.IsMuted ?? false);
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

    private AudioVolumeState? SafeGetMasterVolume()
    {
        try
        {
            return audioVolume?.GetMasterVolume();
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
        new("vol-down", "Volume -", "volume_down", new CommandRequest(ActionType.VolumeDown), Order: 1, Category: "Media", AccentColorHex: "#38BDF8"),
        new("vol-up", "Volume +", "volume_up", new CommandRequest(ActionType.VolumeUp), Order: 2, Category: "Media", AccentColorHex: "#38BDF8"),
        new("vol-mute", "Mute", "volume_off", new CommandRequest(ActionType.VolumeMute), Order: 3, Category: "Media", AccentColorHex: "#F43F5E"),
        new("media-prev", "Prev", "skip_previous", new CommandRequest(ActionType.MediaPrevious), Order: 4, Category: "Media", AccentColorHex: "#10B981"),
        new("media-play", "Play/Pause", "play_pause", new CommandRequest(ActionType.MediaPlayPause), Order: 5, Category: "Media", AccentColorHex: "#10B981"),
        new("media-next", "Next", "skip_next", new CommandRequest(ActionType.MediaNext), Order: 6, Category: "Media", AccentColorHex: "#10B981"),
        new("sys-switch-audio", "Switch Audio", "speaker", new CommandRequest(ActionType.SwitchAudio, new Dictionary<string, string> { ["target"] = "toggle" }), Order: 7, Category: "Media", AccentColorHex: "#8B5CF6"),
        new("sys-clean", "Clean", "cleaning_services", new CommandRequest(ActionType.Clean), Order: 80, Category: "System", AccentColorHex: "#10B981"),
        new("sys-stats", "System Stats", "monitoring", new CommandRequest(ActionType.GetSystemStats), Order: 90, Category: "System", AccentColorHex: "#A855F7"),
        new("sys-lock", "Lock PC", "lock", new CommandRequest(ActionType.LockScreen), Order: 99, Category: "Power", AccentColorHex: "#EF4444"),
        new("sys-sleep", "Sleep", "bedtime", new CommandRequest(ActionType.SleepPc), Order: 100, Category: "Power", AccentColorHex: "#6366F1"),
        new("sys-restart", "Restart", "restart_alt", new CommandRequest(ActionType.RestartPc), Order: 101, Category: "Power", AccentColorHex: "#F59E0B"),
        new("sys-shutdown", "Shutdown", "power_settings_new", new CommandRequest(ActionType.ShutdownPc), Order: 102, Category: "Power", AccentColorHex: "#EF4444")
    ];

    /// <summary>
    /// Mode-specific quick-action buttons shown only while that Mode is active.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<DeckButton>> CreateModeButtons() =>
        new Dictionary<string, IReadOnlyList<DeckButton>>(StringComparer.OrdinalIgnoreCase)
        {
            [DeckModeIds.Idle] =
            [
                new("idle-spotify", "Spotify", "music_note", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "spotify" }), Order: 10, Category: "Idle", AccentColorHex: "#22C55E"),
                new("idle-youtube", "YouTube", "play_circle", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "https://www.youtube.com" }), Order: 11, Category: "Idle", AccentColorHex: "#EF4444"),
                new("idle-notepad", "Notepad", "edit_note", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "notepad" }), Order: 12, Category: "Idle", AccentColorHex: "#14B8A6")
            ],
            [DeckModeIds.Dev] =
            [
                new("dev-terminal", "Terminal", "terminal", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "terminal" }), Order: 21, Category: "DEV", AccentColorHex: "#3B82F6"),
                new("dev-mic-mute", "Mic Mute", "mic_off", new CommandRequest(ActionType.KeyCombo, new Dictionary<string, string> { ["keys"] = "CTRL+SHIFT+M" }), Order: 22, Category: "DEV", AccentColorHex: "#F59E0B"),
                new("dev-notepad", "Notepad", "edit_note", new CommandRequest(ActionType.LaunchApp, new Dictionary<string, string> { ["target"] = "notepad" }), Order: 23, Category: "DEV", AccentColorHex: "#14B8A6")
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
