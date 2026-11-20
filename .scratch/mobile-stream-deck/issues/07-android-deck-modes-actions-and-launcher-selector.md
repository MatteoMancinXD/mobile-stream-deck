# 07: Android Deck Screen — Modes, Quick Actions & Gaming Launcher Selector

**What to build:** Deliver the interactive Android `Deck` screen and `Gaming` `Launcher Preset` configuration flow: users can trigger exclusive `Mode Transitions` (`Gaming`, `DEV`, `Studio`, `Idle`), tap quick actions (`Clean`, Volume/Media, System Stats) with clear visual feedback, and pick their preferred `Gaming` `Launcher Preset` (`Ubisoft Connect`, `Steam`, `Epic Games`) from `Settings` synced directly to `Deck Configuration` on the `PC Agent`.

**Blocked by:** 04: Full Mode Transitions (Gaming, DEV, Studio) with Smart Diff & Configurable Launcher, 06: Android Project Scaffold, Settings Screen & Live SignalR Connection

**Status:** ready-for-agent

- [ ] The `Deck` screen displays mutually exclusive `Mode` controls (`Gaming`, `DEV`, `Studio`, `Idle`) clearly highlighting the active `Mode` and showing transition progress.
- [ ] Tapping a `Mode` triggers a real `Mode Transition` on the `PC Agent` over SignalR and updates the UI when `DeckStateChanged` arrives.
- [ ] Quick action tiles (`Clean`, Volume Up/Down/Mute, Media Play/Pause/Next/Previous, System Stats) dispatch commands and display clear success/error feedback or stats output.
- [ ] The `Settings` screen lists available `Launcher Presets` (`Ubisoft Connect`, `Steam`, `Epic Games`), shows the currently active preset from the `PC Agent`, and saves changes back to `Deck Configuration` on the `PC Agent` (effective on the next `Gaming` activation).
- [ ] ViewModel unit tests and Jetpack Compose UI tests verify `Mode` selection, quick action dispatch, and `Launcher Preset` updates against a fake transport.
