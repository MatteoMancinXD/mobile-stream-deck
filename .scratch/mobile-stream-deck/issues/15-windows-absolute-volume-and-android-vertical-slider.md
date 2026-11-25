# 15: Absolute Windows Volume Control & Configurable Vertical Volume Slider on Android

**What to build:** Add native Windows master volume reading and absolute setting (`0–100%` + mute state) to the `PC Agent` and shared contract, and replace the Android `Volume -` / `Volume +` tiles with a dedicated vertical volume slider by default—with a persisted toggle in Android `Settings` allowing the user to switch back to classic volume buttons anytime.

**Blocked by:** 03: Windows Audio Output Switching (Echo dot <-> HyperX Cloud 3), 11: Android Horizontal Stream Deck Redesign, Power Confirmations & Recent Activity in Settings

**Status:** ready-for-agent

- [ ] The shared contract adds `SetVolume` (accepting `level` `0..100`) and includes current `VolumePercent` and `IsMuted` in `DeckState`.
- [ ] `IAudioDeviceService` (or a sibling audio volume seam) reads and sets the Windows default playback master volume and mute state natively via CoreAudio (`IAudioEndpointVolume`), broadcasting updated `DeckState` after changes.
- [ ] On the Android `Deck`, when Volume Control Style is set to `Vertical Slider` (the default), a dedicated vertical slider control is displayed alongside the button grid (synced to `DeckState.volumePercent`, with mute indicator/toggle and smooth debounced `SetVolume` updates) and the redundant `Volume -` / `Volume +` grid tiles are hidden to free grid space.
- [ ] In Android `Settings`, a persisted `Volume Control Style` preference lets the user switch between `Vertical Slider` and `Buttons`; selecting `Buttons` hides the vertical slider and restores the `Volume -` / `Volume +` tiles in the grid.
- [ ] Automated .NET tests verify `SetVolume` bounds validation, CoreAudio seam calls, and `DeckState` volume reporting; Android ViewModel and Compose UI tests verify both slider and button modes plus preference persistence.
