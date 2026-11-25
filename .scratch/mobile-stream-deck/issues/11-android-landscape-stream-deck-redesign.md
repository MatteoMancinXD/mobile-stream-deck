# 11: Android Horizontal Stream Deck Redesign, Power Confirmations & Recent Activity in Settings

**What to build:** Redesign the Android app into a native `sensorLandscape` Stream Deck experience: remove the bottom navigation bar, place a compact left column (connection status dot + minimal active `Mode` label + small `Settings` icon, the 4 `Mode` buttons, and `CHIUDI TUTTO`), show a non-scrolling 5×3 icon-first button grid on the right (12 base buttons + up to 3 active-`Mode` buttons) using the existing dark color palette, add 1-step confirmation dialogs for `Restart` and `Shutdown`, remove persistent action logs from `Deck`, and display a compact last-10 actions history inside `Settings`.

**Blocked by:** 08: Android CHIUDI TUTTO Button with Mandatory Double Confirmation, 10: PC Power Actions (Sleep, Restart, Shutdown) & 12-Button Base Catalog

**Status:** ready-for-agent

- [ ] The Android app runs natively in `sensorLandscape` orientation with no bottom navigation bar; `Settings` opens from a compact icon button in the top-left header and returns cleanly to `Deck`.
- [ ] The `Deck` header stays minimal: a green/amber/red connection status dot (tappable to reconnect when disconnected), a compact active `Mode` indicator, and the `Settings` icon.
- [ ] The left column displays the 4 `Mode` controls (`Idle`, `Gaming`, `DEV`, `Studio`) in compact form plus the red `CHIUDI TUTTO` button at the bottom (retaining its mandatory 2-step confirmation).
- [ ] The right main pane renders all 12 base buttons plus up to 3 active-`Mode` buttons in a 5×3 grid visible without scrolling in landscape, giving clear visual priority to distinct Material icons (Volume, Media, Clean, Stats, Lock, Sleep, Restart, Shutdown, and Mode actions) over short labels while preserving the existing dark color palette.
- [ ] Tapping `Lock PC` or `Sleep` dispatches immediately (1 tap); tapping `Restart` or `Shutdown` opens a 1-step confirmation dialog and dispatches only when confirmed.
- [ ] The `Deck` screen shows no persistent action log banner (brief error notice only on failure); the last 10 executed actions (timestamp, title, outcome, and details such as `System Stats` or `CHIUDI TUTTO` summary) are stored in `DeckViewModel` and viewable in a compact "Recent Activity" section inside `Settings`.
- [ ] ViewModel unit tests and Jetpack Compose UI tests verify the 5×3 grid actions, 1-tap `Lock`/`Sleep`, 1-step `Restart`/`Shutdown` confirmation (cancel and confirm), 2-step `CHIUDI TUTTO`, and the 10-item recent activity history in `Settings`.
