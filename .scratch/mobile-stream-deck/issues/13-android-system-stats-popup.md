# 13: Visible System Stats Popup on Android

**What to build:** Make tapping the `System Stats` button on the Android `Deck` immediately open a clean, dismissible modal popup showing the live PC metrics returned by the `PC Agent` (machine name, agent RAM, CPU count, uptime, and active audio device when available) instead of burying the result only in Settings' Recent Activity list.

**Blocked by:** 11: Android Horizontal Stream Deck Redesign, Power Confirmations & Recent Activity in Settings

**Status:** ready-for-agent

- [ ] Tapping `System Stats` on the Android `Deck` dispatches `GetSystemStats` and opens a compact, legible modal dialog displaying the formatted live PC metrics (Host, Agent RAM, CPUs, Uptime) as soon as the `CommandResult` arrives.
- [ ] Dismissing the dialog (via its close button or outside tap) clears the popup cleanly while still recording the invocation in Settings' Recent Activity history.
- [ ] If `GetSystemStats` fails (e.g., network error), an error notice is shown cleanly without opening an empty stats dialog.
- [ ] ViewModel unit tests and Jetpack Compose UI tests verify that `System Stats` opens the popup with real formatted metrics and dismisses cleanly.
