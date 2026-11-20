# 09: Azure Cloud Relay — Deck Configuration Sync via Azure Blob Storage

**What to build:** Deliver the Phase 3 .NET `Cloud Relay` backend (targeting Azure Container Apps) that stores and synchronizes `Deck Configuration` JSON in Azure Blob Storage, allowing both the `PC Agent` and the Android client to push and pull configuration updates consistently across devices.

**Blocked by:** 01: Exclusive Modes, Deck Configuration JSON & Pairing Token Auth, 07: Android Deck Screen — Modes, Quick Actions & Gaming Launcher Selector

**Status:** ready-for-agent

- [ ] A new ASP.NET Core `Cloud Relay` service exposes authenticated endpoints to read and write versioned `Deck Configuration` backed by Azure Blob Storage.
- [ ] The `PC Agent` syncs local `Deck Configuration` changes to the `Cloud Relay` and pulls newer remote configurations on startup or sync trigger while continuing to work offline when Azure is unreachable.
- [ ] The Android client can fetch and update `Deck Configuration` (including `Launcher Preset`) via the `Cloud Relay` when cloud sync is enabled.
- [ ] Automated tests verify config versioning, conflict/offline fallback, and storage persistence against a fake Blob Storage boundary.
