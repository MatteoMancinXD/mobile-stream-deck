# 01: Exclusive Modes, Deck Configuration JSON & Pairing Token Auth

**What to build:** Refactor the `PC Agent` from composable modes to mutually exclusive `Modes` (`Idle`, `Gaming`, `DEV`, `Studio`), introduce a persisted JSON `Deck Configuration` readable and updatable over HTTP and SignalR, enforce `Pairing Token` authentication on all protected HTTP and SignalR calls, and update the built-in web tester to authenticate with the token and switch exclusive `Modes`.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] `DeckState` represents a single active `Mode` (`Idle`, `Gaming`, `DEV`, or `Studio`) rather than multiple simultaneous modes.
- [ ] `Deck Configuration` loads from and persists to a local JSON file with defaults for `Gaming`, `DEV`, `Studio`, audio device names (`Autoparlanti (Echo dot)` and `Cuffie (HyperX Cloud 3)`), `Launcher Presets` (`Ubisoft Connect` default, `Steam`, `Epic Games`), `Safety Whitelist`, URLs, Spotify playlist URI, and `Pairing Token`.
- [ ] Clients can read and update configurable preferences (including the selected `Gaming` `Launcher Preset`) via the `PC Agent` contract and changes survive a restart.
- [ ] Requests to protected HTTP routes and the SignalR hub without a valid `Pairing Token` are rejected; requests with the valid token succeed.
- [ ] The built-in web tester lets the user enter/store the `Pairing Token`, view the active `Mode`, and switch between exclusive `Modes`.
- [ ] Automated tests verify exclusive `Mode` state, JSON persistence/reload, and `Pairing Token` authorization.
