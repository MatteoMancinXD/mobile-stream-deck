# 09: Resilient DEV Mode Launch & Non-Crashing Mode Transition Error Handling

**What to build:** Fix the HTTP 500 error triggered when switching to `DEV` `Mode` by resolving the `antigravity` alias to the local Antigravity IDE executable (with fallback to `PATH` or an explicit configured path) and making `Mode Transition` launches resilient so a missing or failing application logs an error and still completes the remaining actions (opening URLs and broadcasting updated `DeckState`).

**Blocked by:** 04: Full Mode Transitions (Gaming, DEV, Studio) with Smart Diff & Configurable Launcher

**Status:** ready-for-agent

- [ ] Activating `DEV` `Mode` resolves the `antigravity` app target to the local user Antigravity IDE installation when present (falling back cleanly to `PATH` or an explicit executable path if customized in `Deck Configuration`) and opens `https://github.com`.
- [ ] If any app, URL, Spotify URI, or `Launcher Preset` throws or fails to start during a `Mode Transition`, the `PC Agent` catches and logs the failure instead of returning HTTP 500 or aborting the SignalR invocation.
- [ ] Even when one app in a `Mode` fails to launch, the remaining apps/URLs still launch, the active `Mode` updates cleanly, and `DeckStateChanged` is broadcast to connected clients.
- [ ] Automated tests over `IProcessLauncher` verify both `DEV` `Mode` executable resolution and non-crashing partial-failure transitions (HTTP and SignalR).
