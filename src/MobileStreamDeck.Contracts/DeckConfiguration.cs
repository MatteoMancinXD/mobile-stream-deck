namespace MobileStreamDeck.Contracts;

/// <summary>
/// The persisted user preferences governing the Deck (see GLOSSARY: Deck Configuration).
/// Properties left out of a JSON document keep their defaults, so a partial file is still valid.
/// </summary>
public sealed record DeckConfiguration
{
    public string PairingToken { get; init; } = string.Empty;

    public string DefaultAudioDevice { get; init; } = "Altoparlanti (Echo Dot-7AW)";

    public string GamingAudioDevice { get; init; } = "Cuffie (HyperX Cloud III)";

    public string SelectedGamingLauncherId { get; init; } = "ubisoft";

    public IReadOnlyList<LauncherPreset> LauncherPresets { get; init; } =
    [
        new("ubisoft", "Ubisoft Connect", "uplay://"),
        new("steam", "Steam", "steam://open/main"),
        new("epic", "Epic Games", "com.epicgames.launcher://")
    ];

    public IReadOnlyList<string> SafetyWhitelist { get; init; } =
    [
        "chrome", "msedge", "firefox", "brave", "opera",
        "WINWORD", "EXCEL", "POWERPNT", "ONENOTE",
        "ArtCraft"
    ];

    public IReadOnlyList<ModeDefinition> Modes { get; init; } =
    [
        new(
            Id: DeckModeIds.Gaming,
            Name: "Gaming",
            Icon: "sports_esports",
            Description: "Discord, Spotify e il Launcher Preset selezionato; audio sulle cuffie",
            Apps: ["discord", "spotify"],
            Urls: [],
            SpotifyPlaylistUri: null,
            UsesGamingLauncher: true),
        new(
            Id: DeckModeIds.Dev,
            Name: "DEV",
            Icon: "code",
            Description: "Antigravity, Antigravity IDE e GitHub",
            Apps: ["antigravity", "antigravity-ide"],
            Urls: ["https://github.com"],
            SpotifyPlaylistUri: null,
            UsesGamingLauncher: false),
        new(
            Id: DeckModeIds.Studio,
            Name: "Studio",
            Icon: "school",
            Description: "NotebookLM, Webeep e la playlist Lofi Study 2026",
            Apps: [],
            Urls: ["https://notebooklm.google.com", "https://webeep.polimi.it"],
            SpotifyPlaylistUri: "spotify:search:Lofi%20Study%202026",
            UsesGamingLauncher: false)
    ];
}

/// <summary>
/// A configured game launcher choice for Gaming Mode (see GLOSSARY: Launcher Preset).
/// </summary>
public sealed record LauncherPreset(string Id, string Name, string Target);

/// <summary>
/// Definition of a Mode: the applications, web destinations and Spotify playlist it opens.
/// </summary>
public sealed record ModeDefinition(
    string Id,
    string Name,
    string Icon,
    string? Description,
    IReadOnlyList<string> Apps,
    IReadOnlyList<string> Urls,
    string? SpotifyPlaylistUri,
    bool UsesGamingLauncher);

/// <summary>
/// Identifiers of the mutually exclusive Modes. <see cref="Idle"/> means no Mode is active.
/// </summary>
public static class DeckModeIds
{
    public const string Idle = "idle";
    public const string Gaming = "gaming";
    public const string Dev = "dev";
    public const string Studio = "studio";
}
