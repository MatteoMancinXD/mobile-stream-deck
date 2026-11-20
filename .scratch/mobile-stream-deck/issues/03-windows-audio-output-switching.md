# 03: Windows Audio Output Switching (Echo dot <-> HyperX Cloud 3)

**What to build:** Deliver native .NET Windows default playback device switching behind `IAudioDeviceService`, allowing the `PC Agent` to switch between configured output devices (defaulting to `Autoparlanti (Echo dot)` and `Cuffie (HyperX Cloud 3)`), report the active output in `DeckState`, and verify switching end-to-end from the web tester and automated tests.

**Blocked by:** 01: Exclusive Modes, Deck Configuration JSON & Pairing Token Auth

**Status:** ready-for-agent

- [ ] `IAudioDeviceService` lists available playback devices, reads the current default playback device, and switches the default playback device natively in .NET (CoreAudio / `IPolicyConfig`) with no external CLI tools.
- [ ] Device lookup supports case-insensitive exact and partial matching against the configured device names in `Deck Configuration`.
- [ ] Missing or unplugged target devices fail gracefully with a clear error code and message without crashing the `PC Agent` or aborting unrelated actions.
- [ ] An explicit audio-switch command and active audio device info in `DeckState` allow testing device switching directly from the web tester.
- [ ] Automated tests verify exact/partial matching, successful switching, and missing-device handling through fake `IAudioDeviceService`.
