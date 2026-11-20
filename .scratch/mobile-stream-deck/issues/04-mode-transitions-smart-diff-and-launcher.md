# 04: Full Mode Transitions (Gaming, DEV, Studio) with Smart Diff & Configurable Launcher

**What to build:** Deliver the complete `Mode Transition` lifecycle across `Gaming`, `DEV`, `Studio`, and `Idle`: smart-diff graceful teardown of outgoing `Mode` applications and open File Explorer windows (respecting `Safety Whitelist`), automatic audio output switch and restoration for `Gaming`, deterministic `Clean`, and activation of incoming `Mode` destinations including the configurable `Gaming` `Launcher Preset` and `Studio` Spotify playlist URI.

**Blocked by:** 02: Deterministic Clean & Safety Whitelist Engine, 03: Windows Audio Output Switching (Echo dot <-> HyperX Cloud 3)

**Status:** ready-for-agent

- [ ] Transitioning between `Modes` executes in order: outgoing teardown (only apps owned by outgoing `Mode` and not required by incoming `Mode`) + File Explorer window close → audio restoration if leaving `Gaming` → `Clean` → incoming `Mode` activation → `DeckState` broadcast.
- [ ] `Gaming` opens Discord, Spotify, and the currently configured `Launcher Preset` (`Ubisoft Connect` by default, switchable to `Steam` or `Epic Games`) and switches audio output to `Cuffie (HyperX Cloud 3)`.
- [ ] Leaving `Gaming` (to `DEV`, `Studio`, or `Idle`) restores audio output to `Autoparlanti (Echo dot)` and gracefully closes Discord and the active gaming launcher.
- [ ] Transitioning directly from `Gaming` to `Studio` keeps Spotify open (smart diff) while closing Discord and the gaming launcher, then opens NotebookLM (`https://notebooklm.google.com`), Webeep (`https://webeep.polimi.it`), and the configured `Lofi Study 2026` Spotify playlist URI.
- [ ] `DEV` opens Antigravity IDE and `https://github.com` in the default browser; leaving `DEV` gracefully closes Antigravity IDE while leaving the browser untouched via the `Safety Whitelist`.
- [ ] Changing the `Gaming` `Launcher Preset` while `Gaming` is already active updates `Deck Configuration` immediately and applies only on the next `Gaming` activation.
- [ ] Automated tests cover every transition path (`Idle → Gaming`, `Gaming → Studio`, `Gaming → DEV`, `DEV → Idle`), smart diff, audio restoration, `Safety Whitelist` protection, and deferred `Launcher Preset` updates.
