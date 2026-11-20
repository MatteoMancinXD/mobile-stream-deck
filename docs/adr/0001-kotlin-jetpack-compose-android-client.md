---
status: accepted
---

# Kotlin and Jetpack Compose for the Android client

We will build the Android app with Kotlin and Jetpack Compose rather than `.NET MAUI`, even though the PC Agent and cloud backend use C#/.NET. A primary project goal is learning modern native Android development (`@Preview` and Android Emulator workflow), and keeping the PC–mobile contract JSON-first over SignalR avoids tight coupling to C# client libraries.

## Considered Options

- **Kotlin + Jetpack Compose** (chosen): native Android tooling, idiomatic UI previews, stronger learning value for Android development.
- **.NET MAUI**: direct C# contract sharing via `MobileStreamDeck.Contracts`, but abstracts away native Android patterns the user wants to learn.
