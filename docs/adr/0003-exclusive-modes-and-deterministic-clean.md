---
status: accepted
---

# Mutually exclusive Modes with deterministic Clean and graceful teardown

Modes (`Gaming`, `DEV`, `Studio`, and `Idle`) are mutually exclusive—only one Mode is active at a time—and `Clean` is implemented deterministically via Windows APIs and explicit rules rather than AI-driven process termination. An early prototype allowed overlapping Modes, and the brief considered Gemini-assisted cleanup, but mutually exclusive Modes make teardown and audio device restoration predictable, while deterministic `Clean` + graceful `CloseMainWindow` prevents latency, offline failures, and accidental data loss.

## Considered Options

- **Exclusive Modes + deterministic `Clean` + graceful close** (chosen): predictable lifecycle (`Exit → Clean → Enter`), instant offline execution, safe handling of unsaved documents.
- **Composable layered Modes**: harder to reason about audio restoration and outgoing-app teardown.
- **AI-assisted `Clean` (Gemini API)**: introduces latency, cost, and safety risk for automated process termination; kept only as an optional future advisory-only feature.
