# 02: Deterministic Clean & Safety Whitelist Engine

**What to build:** Deliver the end-to-end deterministic `Clean` command on the `PC Agent`, reclaiming unused process working-set memory via Windows APIs and gracefully closing permitted desktop clutter while strictly protecting every application on the `Safety Whitelist` (web browsers, Microsoft Office suite, ArtCraft, and configured editors). Expose `Clean` over SignalR/HTTP and in the web tester.

**Blocked by:** 01: Exclusive Modes, Deck Configuration JSON & Pairing Token Auth

**Status:** ready-for-agent

- [ ] Invoking `Clean` trims working sets on eligible running processes through an OS-boundary `IWindowProcessService` abstraction.
- [ ] `Clean` never closes any application matching the configured `Safety Whitelist` (defaulting to major browsers, Office apps, and ArtCraft) and never terminates critical system processes or the `PC Agent` itself.
- [ ] Any window closed during `Clean` receives a graceful close signal (`CloseMainWindow`) rather than a forced kill.
- [ ] `Clean` returns a structured `CommandResult` summarizing trimmed processes, closed clutter, and skipped protected processes.
- [ ] The built-in web tester exposes a working `Clean` button that displays the result in the log.
- [ ] Automated tests over `IWindowProcessService` verify memory trimming, `Safety Whitelist` enforcement, and graceful close behavior without touching live OS processes.
