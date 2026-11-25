# Mobile Stream Deck

A personal remote-control system where a mobile client controls a Windows PC through structured workspace presets, safe maintenance actions, and optional cloud synchronization.

## Language

### Workspace & Controls

**Deck**:
The remote control surface displayed to the user, exposing available Modes, quick actions, and Full Reset.
_Avoid_: Dashboard, panel, remote screen

**Mode**:
A mutually exclusive workspace preset (`Gaming`, `DEV`, `Studio`, or `Idle` when none is active) that defines the applications, web destinations, and audio output for a specific activity.
_Avoid_: Profile, setup, layer, scene

**Mode Transition**:
The ordered lifecycle shift from an outgoing Mode to an incoming Mode, consisting of graceful teardown of outgoing apps not shared with the incoming Mode and File Explorer windows, audio restoration when leaving a Mode with custom audio, `Clean`, and activation of the incoming Mode.
_Avoid_: Mode switch, reload, profile change

**Launcher Preset**:
A configured game launcher choice for `Gaming` Mode (`Ubisoft Connect` by default, switchable to `Steam`, `Epic Games`, or custom entries) that takes effect on the next `Gaming` activation.
_Avoid_: Game store, gaming app

**Deck Configuration**:
The persisted user preferences governing the Deck, including the selected Gaming launcher, audio device names, Safety Whitelist entries, and Mode definitions.
_Avoid_: Settings file, app state, preferences blob

**Power Action**:
One of the four PC power controls exposed on the Deck (`Lock PC`, `Sleep`, `Restart`, `Shutdown`), where non-destructive actions (`Lock PC`, `Sleep`) execute immediately and destructive actions (`Restart`, `Shutdown`) require explicit confirmation.
_Avoid_: System shutdown, power menu

### Safety & Maintenance

**Clean**:
A deterministic PC maintenance operation that reclaims unused memory and gracefully removes permitted desktop clutter without interrupting protected user work.
_Avoid_: RAM boost, AI cleanup, force kill

**Safety Whitelist**:
The set of protected applications (browsers, Office suite, ArtCraft, and user-configured editors) that are never closed automatically during `Clean` or a Mode Transition.
_Avoid_: Ignore list, safe apps, exclusion list

**Full Reset (`CHIUDI TUTTO`)**:
An explicit, double-confirmed action that gracefully closes all open desktop user applications—including those on the Safety Whitelist—runs `Clean`, and returns the Deck to `Idle`.
_Avoid_: Panic button, force close, shutdown

### System Roles

**PC Agent**:
The local Windows companion that owns Deck Configuration, executes desktop and audio operations, and reports Deck state to connected clients.
_Avoid_: Local server, daemon, host app

**Pairing Token**:
A shared secret configured on the PC Agent and mobile client to authorize local-network commands and configuration changes.
_Avoid_: Password, session cookie, JWT

**Cloud Relay**:
The remote cloud service that synchronizes Deck Configuration across devices and delivers remote commands to the PC Agent when the mobile client is outside the local network.
_Avoid_: Sync server, cloud agent, remote proxy
