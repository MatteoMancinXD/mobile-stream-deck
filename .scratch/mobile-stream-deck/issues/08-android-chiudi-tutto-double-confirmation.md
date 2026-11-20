# 08: Android CHIUDI TUTTO Button with Mandatory Double Confirmation

**What to build:** Add the dedicated `CHIUDI TUTTO` button to the Android `Deck` screen protected by a mandatory two-step confirmation dialog so accidental taps cannot trigger `Full Reset`, dispatching `Full Reset` to the `PC Agent` only after the second explicit confirmation and updating the `Deck` to `Idle`.

**Blocked by:** 05: Full Reset (CHIUDI TUTTO) on PC Agent & Web Tester, 07: Android Deck Screen — Modes, Quick Actions & Gaming Launcher Selector

**Status:** ready-for-agent

- [ ] The `Deck` screen displays a distinct, high-visibility `CHIUDI TUTTO` button visually separated from routine quick actions.
- [ ] Tapping `CHIUDI TUTTO` opens Step 1 confirmation warning that all open desktop apps (including browsers and `Safety Whitelist` apps) will be asked to close.
- [ ] Confirming Step 1 advances to Step 2 final confirmation; dismissing or cancelling at either step sends zero commands to the `PC Agent`.
- [ ] Confirming Step 2 dispatches `Full Reset` to the `PC Agent`, displays execution feedback, and transitions the `Deck` UI to `Idle`.
- [ ] Jetpack Compose UI tests verify cancellation at Step 1, cancellation at Step 2, and command dispatch only after completing both confirmation steps.
