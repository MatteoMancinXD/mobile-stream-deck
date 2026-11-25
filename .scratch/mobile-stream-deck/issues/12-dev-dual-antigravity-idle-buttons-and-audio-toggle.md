# 12: DEV Dual Antigravity Launch, Idle/DEV Quick Buttons & Universal Audio Toggle

**What to build:** Enhance `DEV` `Mode` so it launches both Antigravity and Antigravity IDE (gracefully closing both when leaving `DEV`), add quick-launch buttons for Spotify, YouTube, and Notepad in `Idle` (plus Notepad in `DEV`), and expose a universal one-tap Audio Switch button across every `Mode` (`Idle`, `Gaming`, `DEV`, `Studio`) that toggles Windows default playback between speakers and headset.

**Blocked by:** 03: Windows Audio Output Switching (Echo dot <-> HyperX Cloud 3), 09: Resilient DEV Mode Launch & Non-Crashing Mode Transition Error Handling, 10: PC Power Actions (Sleep, Restart, Shutdown) & 12-Button Base Catalog

**Status:** ready-for-agent

- [ ] Activating `DEV` `Mode` launches both the standard Antigravity executable and the Antigravity IDE executable (each resolved cleanly with resilient error handling) alongside `https://github.com`, and leaving `DEV` gracefully closes both.
- [ ] While `Idle` is active, the `Deck` exposes quick buttons to open Spotify, YouTube (`https://www.youtube.com`), and Notepad; while `DEV` is active, Notepad is also exposed alongside existing `DEV` quick buttons.
- [ ] A universal `Switch Audio` button is present in every `Mode` (`Idle`, `Gaming`, `DEV`, `Studio`) and toggles Windows default playback output between the configured default speakers (`DefaultAudioDevice`) and headset (`GamingAudioDevice`), broadcasting the updated `ActiveAudioDevice` in `DeckState`.
- [ ] The Android `Deck` and built-in web tester display clear icons for the new `Idle`/`DEV` buttons (Spotify, YouTube, Notepad) and the universal `Switch Audio` button (reflecting headset vs. speakers).
- [ ] Automated .NET tests verify dual Antigravity launch/teardown, `Idle`/`DEV` button catalogs, and toggle audio switching in both directions.
