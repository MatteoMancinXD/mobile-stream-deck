# 05: Full Reset (CHIUDI TUTTO) on PC Agent & Web Tester

**What to build:** Deliver the end-to-end `Full Reset (CHIUDI TUTTO)` command on the `PC Agent` and built-in web tester, gracefully closing all open user desktop applications—including browsers and `Safety Whitelist` apps—restoring default audio output, running `Clean`, and returning the `Deck` to `Idle`.

**Blocked by:** 02: Deterministic Clean & Safety Whitelist Engine, 03: Windows Audio Output Switching (Echo dot <-> HyperX Cloud 3), 04: Full Mode Transitions (Gaming, DEV, Studio) with Smart Diff & Configurable Launcher

**Status:** ready-for-agent

- [ ] `Full Reset` sends graceful close signals (`CloseMainWindow`) to all open user desktop applications, explicitly including `Safety Whitelist` apps (browsers, Office, ArtCraft), so unsaved documents trigger Windows save prompts instead of being killed.
- [ ] `Full Reset` closes open File Explorer windows, never closes the `PC Agent` itself or critical Windows system processes, restores default audio output (`Autoparlanti (Echo dot)`), runs `Clean`, and transitions the `Deck` to `Idle`.
- [ ] Connected SignalR clients receive both the `Full Reset` `CommandResult` summary and the updated `Idle` `DeckState`.
- [ ] The built-in web tester displays a visually distinct `CHIUDI TUTTO` button guarded by a two-step confirmation before dispatching `Full Reset`.
- [ ] Automated tests verify that `Full Reset` gracefully closes both normal and `Safety Whitelist` user apps, restores default audio, invokes `Clean`, and returns to `Idle`.
