# 10: PC Power Actions (Sleep, Restart, Shutdown) & 12-Button Base Catalog

**What to build:** Add `Sleep`, `Restart`, and `Shutdown` `Power Actions` end-to-end across the shared contract, testable `ISystemActions` OS seam, command handlers, and built-in web tester, and expand the base `Deck` catalog to 12 always-available buttons (`Volume -`, `Volume +`, `Mute`, `Prev`, `Play/Pause`, `Next`, `Clean`, `Stats`, `Lock PC`, `Sleep`, `Restart`, `Shutdown`) with semantic icon keys.

**Blocked by:** 01: Exclusive Modes, Deck Configuration JSON & Pairing Token Auth, 04: Full Mode Transitions (Gaming, DEV, Studio) with Smart Diff & Configurable Launcher

**Status:** ready-for-agent

- [ ] The shared contract exposes `SleepPc`, `RestartPc`, and `ShutdownPc` action types alongside `LockScreen`.
- [ ] `ISystemActions` provides testable `Sleep`, `Restart`, and `Shutdown` operations backed by native Windows APIs / system commands on Windows, returning structured `CommandResult` responses (`Ok` or `Fail` with error code) through the command dispatcher.
- [ ] The base `Deck` button catalog returns 12 ordered base buttons (`Volume -`, `Volume +`, `Mute`, `Prev`, `Play/Pause`, `Next`, `Clean`, `System Stats`, `Lock PC`, `Sleep`, `Restart`, `Shutdown`) with clear icon identifiers, while active `Modes` contribute up to 3 contextual buttons (fitting within 15 total slots).
- [ ] The built-in web tester exposes the new `Power Actions` with a confirmation prompt before sending `Restart` or `Shutdown`.
- [ ] Automated unit and HTTP pipeline tests verify `SleepPc`, `RestartPc`, `ShutdownPc`, and the 12-button base catalog through fake `ISystemActions` without affecting the host PC.
