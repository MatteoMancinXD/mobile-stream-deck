# 06: Android Project Scaffold, Settings Screen & Live SignalR Connection

**What to build:** Create the native Kotlin + Jetpack Compose Android project so it builds and launches on the local Android Emulator, featuring a `Settings` screen (PC Agent host/port with a one-tap `10.0.2.2:5284` Emulator preset, LAN IP support, and `Pairing Token`) and a live authenticated SignalR connection that displays real-time connection status and `DeckState`.

**Blocked by:** 01: Exclusive Modes, Deck Configuration JSON & Pairing Token Auth

**Status:** ready-for-agent

- [ ] A Gradle Kotlin + Jetpack Compose Android project compiles cleanly and runs on the local Android Emulator.
- [ ] The `Settings` screen persists host, port, and `Pairing Token` locally and provides a quick preset button for the Android Emulator host (`10.0.2.2:5284`) alongside manual LAN IP entry.
- [ ] The app connects to the `PC Agent` SignalR hub using the configured `Pairing Token`, handles reconnect/error states cleanly, and displays live connection status (`Connected` / `Connecting` / `Disconnected` / `Auth Error`).
- [ ] Connecting immediately loads and displays the current active `Mode` and available buttons from `DeckState`.
- [ ] Unit tests validate `Settings` persistence, connection state transitions, and auth error handling against a fake `DeckTransport`.
