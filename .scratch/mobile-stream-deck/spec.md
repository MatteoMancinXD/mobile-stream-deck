# Mobile Stream Deck — Specification

**Status:** ready-for-agent

## Problem Statement

Managing a Windows PC across distinct daily activities (`Gaming`, `DEV`, and `Studio`) requires repetitive manual steps: closing leftover apps and File Explorer windows, freeing RAM, switching Windows audio output between speakers (`Autoparlanti (Echo dot)`) and headset (`Cuffie (HyperX Cloud 3)`), opening the right IDE or browser workspaces, and starting music playlists. Performing these switches manually breaks focus, risks leaving background clutter running, and offers no safe one-tap control from a mobile device either on local Wi-Fi or remotely. At the same time, the user wants to build this system incrementally as a hands-on vehicle for learning C# / .NET, native Android development (via Android Emulator), and Microsoft Azure distributed architectures.

## Solution

Build **Mobile Stream Deck**, a three-phase personal remote-control system consisting of:

1. **PC Agent (.NET / ASP.NET Core + SignalR on Windows)**: Owns `Deck Configuration`, authenticates local clients with a `Pairing Token`, executes deterministic `Clean`, native Windows audio output switching, `Mode Transitions` (`Gaming`, `DEV`, `Studio`, and `Idle`) with smart outgoing/incoming diff and `Safety Whitelist` protection, and `Full Reset (CHIUDI TUTTO)`. Includes a built-in web tester so every Phase 1 capability is verifiable before the mobile app exists.
2. **Android Client (Kotlin + Jetpack Compose)**: A two-screen mobile app (`Deck` and `Settings`) developed and tested on the local Android Emulator (`10.0.2.2`) as well as physical phones over LAN Wi-Fi. Displays real-time `Deck` state over SignalR, triggers `Mode Transitions`, quick actions, and a double-confirmed `CHIUDI TUTTO`, and allows updating the `Gaming` `Launcher Preset` directly from the phone.
3. **Cloud Relay (.NET on Microsoft Azure)**: Extends `Deck Configuration` persistence to Azure Blob Storage for cross-device sync and adds an outbound-only command bridge from the `PC Agent` to Azure (Azure Service Bus / Azure SignalR) so the Android app can control the PC safely from outside the home network without router port forwarding.

## User Stories

1. As a PC user, I want only one `Mode` (`Gaming`, `DEV`, `Studio`, or `Idle`) active at a time, so that desktop teardown and audio output restoration behave predictably.
2. As a PC user, I want my `Deck Configuration` persisted on disk in JSON, so that my `Launcher Preset`, audio device names, `Safety Whitelist`, URLs, and Spotify playlist URI survive restarts.
3. As a PC user, I want the `PC Agent` to require a shared `Pairing Token` for HTTP and SignalR connections on my local Wi-Fi, so that unauthorized devices on the same network cannot run commands or trigger `CHIUDI TUTTO`.
4. As a PC user, I want to run `Clean` on demand or automatically during a `Mode Transition`, so that unused working-set memory is trimmed and permitted desktop clutter is closed deterministically and offline.
5. As a PC user, I want a `Safety Whitelist` that protects all major web browsers, the Microsoft Office suite, ArtCraft, and custom user-configured editors, so that `Clean` and `Mode Transitions` never close my open tabs or destroy unsaved documents.
6. As a PC user, I want `Mode Transitions` and `Full Reset (CHIUDI TUTTO)` to send graceful window-close signals rather than hard-killing processes, so that Windows prompts me to save unsaved work whenever an editor has dirty buffers.
7. As a PC user, I want to activate `Gaming` `Mode`, so that Discord, Spotify, and my selected `Launcher Preset` (`Ubisoft Connect` by default) launch automatically and Windows switches audio output from `Autoparlanti (Echo dot)` to `Cuffie (HyperX Cloud 3)`.
8. As a PC user, I want leaving `Gaming` `Mode` (for another `Mode` or `Idle`) to restore Windows audio output back to `Autoparlanti (Echo dot)`, so that speakers work again without digging into Windows Sound Settings.
9. As a PC user, I want to change the `Gaming` `Launcher Preset` between `Ubisoft Connect`, `Steam`, and `Epic Games` (or custom entries in `Deck Configuration`) from the mobile app, so that `Gaming` launches the store I am currently playing on.
10. As a PC user, I want changing the `Launcher Preset` while already in `Gaming` `Mode` to take effect only on the next `Gaming` activation, so that my active game session is never interrupted.
11. As a PC user, I want to activate `DEV` `Mode`, so that Antigravity IDE opens and my default browser opens GitHub (`https://github.com`).
12. As a PC user, I want leaving `DEV` `Mode` to gracefully close Antigravity IDE (while leaving the browser untouched via the `Safety Whitelist`), so that my desktop stays clean when switching to another activity.
13. As a PC user, I want to activate `Studio` `Mode`, so that my default browser opens NotebookLM (`https://notebooklm.google.com`) and Webeep (`https://webeep.polimi.it`) and Spotify opens my configured `Lofi Study 2026` playlist URI.
14. As a PC user, I want switching directly between `Gaming` and `Studio` to use a smart diff of outgoing vs. incoming applications, so that Spotify stays open while Discord and the gaming launcher close gracefully.
15. As a PC user, I want `Mode Transitions` to close leftover File Explorer windows alongside outgoing `Mode` apps, so that temporary folders do not clutter the next workspace.
16. As a PC user, I want a `Full Reset (CHIUDI TUTTO)` action that gracefully closes all open desktop user applications—including browsers and `Safety Whitelist` apps—restores default audio, runs `Clean`, and returns the `Deck` to `Idle`, so that I can wipe the desktop cleanly at the end of a session.
17. As a PC user, I want quick actions on the `Deck` (Volume Up/Down/Mute, Media Previous/Play-Pause/Next, `Clean`, System Stats, and `Power Actions`: `Lock PC`, `Sleep`, `Restart`, `Shutdown`), so that common controls are always one tap away regardless of the active `Mode`.
18. As a PC user, I want switching to `DEV` `Mode` to locate Antigravity IDE reliably and never fail with an HTTP 500 if a single configured app cannot be launched, so that `Mode Transitions` remain resilient and still open web destinations and update `Deck` state.
19. As an Android user, I want `Lock PC` and `Sleep` to execute with a single tap while `Restart` and `Shutdown` require an explicit 1-step confirmation dialog, so that destructive power commands cannot fire accidentally.
20. As an Android user resting my phone horizontally like a physical Stream Deck, I want a native `sensorLandscape` layout with no bottom navigation bar, a compact left column (connection status dot, minimal active `Mode` indicator, `Settings` icon, the 4 `Mode` buttons, and `CHIUDI TUTTO`), and a non-scrolling 5×3 icon-first grid on the right showing all 12 base buttons plus up to 3 active-`Mode` buttons, so that every control is reachable immediately without scrolling.
21. As an Android user, I want the main `Deck` screen free of persistent action logs while keeping a compact history of the last 10 actions inside `Settings`, so that the control surface stays uncluttered while diagnostics remain accessible.
22. As a developer working on Phase 1, I want a built-in web tester hosted by the `PC Agent` supporting `Pairing Token` auth, `Mode` switching, `Clean`, `Power Actions`, and double-confirmed `CHIUDI TUTTO`, so that I can verify every feature in a browser before writing Android code.
23. As an Android user, I want a native Kotlin + Jetpack Compose app that connects to the `PC Agent` over SignalR and shows live connection status and the active `Mode`, so that I always know whether commands will reach my PC.
24. As an Android developer testing on PC, I want a `Settings` screen with a one-tap Android Emulator host preset (`10.0.2.2:5284`), custom LAN IP/port entry, `Pairing Token` field, and `Launcher Preset` selector, so that I can test seamlessly on the Emulator and then switch to a physical phone.
25. As an Android user, I want the `CHIUDI TUTTO` button on the `Deck` screen to require an explicit two-step confirmation dialog before sending `Full Reset`, so that an accidental tap never closes all my desktop applications.
26. As a mobile user switching devices or reinstalling the app, I want `Deck Configuration` synchronized via an Azure `Cloud Relay` backed by Azure Blob Storage, so that my `Launcher Preset`, `Safety Whitelist`, and `Mode` settings stay consistent across devices.
27. As a remote user away from home Wi-Fi, I want my Android app to send commands through the Azure `Cloud Relay` while my `PC Agent` maintains an outbound-only connection to Azure, so that I can trigger `Mode Transitions`, `Clean`, `Power Actions`, or `Full Reset` remotely without exposing router ports.

## Implementation Decisions

- **Exclusive `Mode` State Machine (ADR-0003)**: Refactor the `PC Agent` contract and profile service from multi-mode layering to a single active `Mode` (`Idle`, `Gaming`, `DEV`, `Studio`). `DeckState` reports `ActiveModeId` (nullable or `"idle"`), `AvailableModes`, `QuickActions`, current audio output label, and `Deck Configuration` summary.
- **Mode Transition Lifecycle & Smart Diff**: Transitioning from `outgoing` to `incoming` executes in deterministic order:
  1. Compute `appsToClose = outgoing.OwnedApps - incoming.OwnedApps` (excluding any process matching `Safety Whitelist`).
  2. Gracefully close `appsToClose` and open File Explorer windows via window-close signals (`CloseMainWindow` / shell Explorer window close).
  3. If `outgoing` customized Windows audio output (e.g., `Gaming`) and `incoming` does not keep that same device, restore the configured default audio device (`Autoparlanti (Echo dot)`).
  4. Run deterministic `Clean` (trim working sets on non-critical processes and close permitted clutter outside `Safety Whitelist`).
  5. Activate `incoming`: switch audio output if specified (`Cuffie (HyperX Cloud 3)` for `Gaming`), launch incoming apps/URLs/`Launcher Preset`/Spotify playlist URI (`spotify:playlist:...`).
  6. Broadcast updated `DeckState` to all connected SignalR clients.
- **`Full Reset (CHIUDI TUTTO)` Lifecycle**: Enumerates all user-owned visible desktop windows (bypassing `Safety Whitelist` while still using graceful `CloseMainWindow` so unsaved work triggers save dialogs), closes File Explorer windows, restores default audio output, runs `Clean`, sets active `Mode` to `Idle`, and broadcasts `DeckState`.
- **Persisted `Deck Configuration`**: Stored as a local JSON document managed by the `PC Agent`, containing:
  - `PairingToken` (auto-generated or user-configured)
  - `DefaultAudioDevice` (`Autoparlanti (Echo dot)`) and `GamingAudioDevice` (`Cuffie (HyperX Cloud 3)`)
  - `SelectedGamingLauncherId` (`ubisoft` default) and `LauncherPresets` (`ubisoft`, `steam`, `epic`, extensible)
  - `SafetyWhitelist` process names (defaulting to `chrome`, `msedge`, `firefox`, `brave`, `opera`, `WINWORD`, `EXCEL`, `POWERPNT`, `ONENOTE`, `ArtCraft`)
  - `Modes` definitions including `DEV` (Antigravity IDE + `https://github.com`), `Studio` (`https://notebooklm.google.com`, `https://webeep.polimi.it`, Spotify `Lofi Study 2026` URI), and `Gaming` (Discord, Spotify, dynamic `Launcher Preset`, Gaming audio device).
  - Updating `SelectedGamingLauncherId` persists immediately and applies on the next `Gaming` activation without interrupting an active `Gaming` session.
- **LAN Security & Cloud Topology (ADR-0004)**:
  - Phase 1–2: All mutating and state-reading HTTP routes and the SignalR hub validate the shared `Pairing Token` (via header for HTTP and access-token/query or header for SignalR), while `/health` and static web-tester assets remain accessible so the UI can prompt for the token.
  - Phase 3: The `PC Agent` connects outbound-only to the Azure `Cloud Relay` (Azure Service Bus / Azure SignalR) and syncs `Deck Configuration` with Azure Blob Storage; no inbound ports are opened on the home router.
- **Native Windows Interop Boundaries**:
  - Windows audio output switching uses native .NET COM CoreAudio (`IPolicyConfig`) behind `IAudioDeviceService` with case-insensitive partial/exact device name matching.
  - Process enumeration, graceful closing, File Explorer closing, and working-set trimming live behind `IWindowProcessService`.
- **Resilient `Mode Transition` Launches**: Built-in app aliases resolve known Windows installations (including `antigravity` resolving to the user's local Antigravity executable with fallback to `PATH` or an explicit configured path). Launching individual apps, URLs, or launchers during a `Mode Transition` catches and logs launch failures so a missing executable never aborts the transition with an HTTP 500 or prevents updating and broadcasting `DeckState`.
- **PC `Power Actions` & 12-Button Base Catalog**: Extend the shared command contract and `ISystemActions` OS seam with `SleepPc`, `RestartPc`, and `ShutdownPc` alongside `LockScreen`. Expand the base `Deck` catalog to 12 always-available buttons (`Volume -`, `Volume +`, `Mute`, `Prev`, `Play/Pause`, `Next`, `Clean`, `Stats`, `Lock PC`, `Sleep`, `Restart`, `Shutdown`) with semantic icon keys, plus up to 3 contextual buttons per active `Mode`.
- **Android Client Architecture & Horizontal Stream Deck UX (ADR-0001)**:
  - Native Kotlin + Jetpack Compose app locked to `sensorLandscape`, with clean MVVM (`DeckViewModel`, `SettingsViewModel`), a `DeckTransport` interface backed by the official Java/Kotlin SignalR client + HTTP config calls, persisted local preferences (host, port, `Pairing Token`), and two screens (`Deck` and `Settings`) navigated without a bottom bar (small `Settings` icon in the top header).
  - Left compact column on `Deck`: minimal header (green/amber/red connection dot + active `Mode` label + `Settings` icon), the 4 `Mode` buttons (`Idle`, `Gaming`, `DEV`, `Studio`), and `CHIUDI TUTTO` at the bottom.
  - Right main pane on `Deck`: non-scrolling 5×3 icon-first button grid (15 slots fitting all 12 base actions + up to 3 active-`Mode` actions), preserving the existing dark color palette with icon visual priority over compact labels.
  - Confirmation tiers on Android: `Lock PC` and `Sleep` execute on 1 tap; `Restart` and `Shutdown` require a 1-step confirmation dialog; `CHIUDI TUTTO` requires the mandatory 2-step confirmation dialog.
  - No persistent action log on `Deck` (brief error feedback only); `DeckViewModel` retains an in-memory ring buffer of the last 10 executed actions shown in a compact "Recent Activity" section inside `Settings`.
- **Azure Cloud Platform (ADR-0002)**:
  - Phase 3 introduces a separate .NET `Cloud Relay` project targeting Azure Container Apps, Azure Blob Storage for `Deck Configuration` sync, and Azure Service Bus / Azure SignalR for remote command dispatch.

## Testing Decisions

- **Testing Philosophy**: Test observable external behavior across the highest practical seam rather than internal implementation details. Never perform destructive OS actions (closing real apps, locking the workstation, changing real audio devices, or mutating the user's live config) during automated test runs.
- **PC Agent Seams (`.NET` / `xUnit`)**:
  - Test end-to-end behavior through the ASP.NET Core HTTP/SignalR pipeline and `CommandDispatcher` / `DeckProfileService` while faking only the leaf OS and storage boundaries:
    - Existing OS seams: `IInputSender`, `IProcessLauncher`, `ISystemActions`
    - New OS/storage seams: `IWindowProcessService`, `IAudioDeviceService`, and an injectable path/store for `Deck Configuration` JSON persistence.
  - Prior art: Existing `CommandDispatcherTests` and `DeckProfileServiceTests` already follow the fake-interop-boundary pattern (`FakeInputSender`, `FakeProcessLauncher`, `FakeSystemActions`).
  - Cover: `Pairing Token` enforcement (401/rejected vs. authorized), JSON config persistence and reload, `Safety Whitelist` enforcement during `Clean` and `Mode Transitions`, resilient `DEV` / missing-app launch handling without HTTP 500, `Power Actions` (`Lock`, `Sleep`, `Restart`, `Shutdown`) via fake `ISystemActions`, smart diff on `Gaming → Studio`, audio switch on `Gaming` enter and restoration on exit, deferred `Launcher Preset` changes during active `Gaming`, and `Full Reset` graceful closing of all apps including whitelisted ones.
- **Android Client Seams (`Kotlin` / `JUnit` + `Compose UI Test`)**:
  - Test `DeckViewModel` and `SettingsViewModel` against a fake `DeckTransport` (including the 10-item recent-activity history buffer and `Power Actions` dispatch).
  - Test Compose UI semantics for landscape 5×3 grid rendering, `Mode` selection, `Settings` Emulator preset (`10.0.2.2:5284`), `Launcher Preset` selection, 1-tap `Lock`/`Sleep`, 1-step confirmation for `Restart`/`Shutdown`, recent-activity display in `Settings`, and the mandatory two-step confirmation dialog before `CHIUDI TUTTO` dispatches `Full Reset`.
- **Cloud Relay Seams (`.NET` / `xUnit`)**:
  - Test configuration sync and remote command forwarding against fake Blob Storage and Service Bus / SignalR boundaries.

## Out of Scope

- AI-assisted automatic process termination via Gemini API during `Clean` (deferred to a potential future advisory-only analysis feature).
- Spotify Web API OAuth2 integration and playback state polling (using local `spotify:playlist:...` URI in MVP).
- Force-killing (`Kill()`) unresponsive or dirty-buffer applications automatically during `Mode Transitions` or `Full Reset`.
- Composable / stacked multi-mode activation (superseded by ADR-0003).
- iOS client, Windows System Tray installer/auto-updater, or multi-user SaaS authentication on Azure.

## Further Notes

- Domain terminology is governed by `GLOSSARY.md` at the repository root.
- Key architectural decisions are recorded in `docs/adr/0001` through `docs/adr/0004`.
- Implementation work is broken into 17 vertical tracer-bullet tickets under `.scratch/mobile-stream-deck/issues/` ordered by blocking dependencies (01–08 core MVP, 09–11 power actions & landscape Stream Deck redesign, 12–15 dual Antigravity / Idle & DEV shortcuts / universal audio toggle / visible System Stats popup / fullscreen & collapsible sidebar / vertical volume slider, 16–17 Azure `Cloud Relay`).
