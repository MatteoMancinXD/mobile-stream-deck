# 17: Azure Remote Command Delivery (Outbound-Only PC Agent)

**What to build:** Deliver secure remote command execution from outside the home Wi-Fi by connecting the `PC Agent` outbound-only to the Azure `Cloud Relay` (Azure Service Bus / Azure SignalR) so the Android app can trigger `Mode Transitions`, `Clean`, `Power Actions`, volume control, and `Full Reset` remotely without exposing any router ports.

**Blocked by:** 04: Full Mode Transitions (Gaming, DEV, Studio) with Smart Diff & Configurable Launcher, 05: Full Reset (CHIUDI TUTTO) on PC Agent & Web Tester, 10: PC Power Actions (Sleep, Restart, Shutdown) & 12-Button Base Catalog, 15: Absolute Windows Volume Control & Configurable Vertical Volume Slider on Android, 16: Azure Cloud Relay — Deck Configuration Sync via Azure Blob Storage

**Status:** ready-for-agent

- [ ] The `PC Agent` establishes an authenticated outbound-only worker connection to the Azure `Cloud Relay` (no inbound port forwarding required) and publishes live `DeckState` updates.
- [ ] When the Android client is in remote/cloud mode, commands (`Mode Transition`, `Clean`, quick actions, `Power Actions`, `SetVolume`, and double-confirmed `Full Reset`) route through the `Cloud Relay` to the `PC Agent` and return `CommandResult` back to the phone.
- [ ] Disconnected or offline `PC Agent` states are reported clearly to the mobile client with safe command expiration/rejection so stale remote commands (especially `Full Reset`, `Restart`, and `Shutdown`) never fire unexpectedly hours later.
- [ ] Automated tests verify end-to-end command queuing/forwarding, result correlation, and stale-command expiry over fake Service Bus / SignalR boundaries.
