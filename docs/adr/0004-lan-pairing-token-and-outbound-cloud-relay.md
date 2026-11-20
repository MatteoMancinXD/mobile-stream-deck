---
status: accepted
---

# Shared Pairing Token on LAN and outbound-only PC Agent connection to Azure

Local-network requests (HTTP and SignalR) between the mobile app and PC Agent require a shared Pairing Token, and Phase 3 remote control uses an outbound-only connection from the PC Agent to the Azure Cloud Relay (Azure Service Bus / Azure SignalR). Exposing the PC Agent directly to the internet would require router port-forwarding and dynamic DNS, while an unauthenticated LAN endpoint would let any device on the same Wi-Fi trigger `CHIUDI TUTTO` or launch apps.

## Considered Options

- **LAN Pairing Token + outbound-only Cloud Relay** (chosen): simple local auth during Phase 1–2, zero port-forwarding in Phase 3.
- **Unauthenticated LAN + inbound port-forwarded PC**: unacceptable security exposure for OS-level controls.
- **Full OAuth/OIDC on LAN**: unnecessary complexity before the Azure Cloud Relay exists.
