package com.mobilestreamdeck.settings

/**
 * Connection settings for the local PC Agent SignalR hub.
 */
data class AgentSettings(
    val host: String = EMULATOR_HOST,
    val port: Int = DEFAULT_PORT,
    val pairingToken: String = ""
) {
    fun withEmulatorPreset(): AgentSettings = copy(
        host = EMULATOR_HOST,
        port = DEFAULT_PORT
    )

    fun hubUrl(): String = "http://${host.trim()}:$port/hubs/deck"

    companion object {
        const val EMULATOR_HOST = "10.0.2.2"
        const val DEFAULT_PORT = 5284
    }
}
