# 14: Native Fullscreen Mode & Collapsible Left Sidebar on Android

**What to build:** Run the Android app in native immersive fullscreen (hiding system status and navigation bars with swipe-to-reveal transient bars) and make the left `Mode` sidebar minimizable/expandable via a compact toggle button so collapsing the sidebar gives the right-hand button grid extra horizontal room for more tiles without scrolling.

**Blocked by:** 11: Android Horizontal Stream Deck Redesign, Power Confirmations & Recent Activity in Settings

**Status:** ready-for-agent

- [ ] The Android app enters immersive fullscreen on launch (`sensorLandscape`, status bar and system navigation bar hidden with transient swipe-to-reveal behavior) so the full physical screen acts as a Stream Deck surface.
- [ ] A compact collapse/expand toggle button in the top-left header switches the left sidebar between its full compact `Mode` column and a minimized slim strip (keeping the connection dot, expand button, and `Settings` icon accessible).
- [ ] When the sidebar is minimized, the right-hand button grid automatically expands to fill the reclaimed width, increasing visible tile capacity without vertical scrolling.
- [ ] Toggling the sidebar preserves active `Mode`, connection state, and all confirmation dialogs (`Restart`, `Shutdown`, `CHIUDI TUTTO`).
- [ ] Jetpack Compose UI tests verify collapsing and expanding the sidebar, accessibility of `Settings` and reconnect while collapsed, and grid rendering in both states.
