package com.mobilestreamdeck.settings

/**
 * Controls how master volume is presented on the Android Deck.
 */
enum class VolumeControlStyle(val storageValue: String, val label: String) {
    VERTICAL_SLIDER("vertical_slider", "Vertical Slider"),
    BUTTONS("buttons", "Buttons");

    companion object {
        fun fromStorageValue(raw: String?): VolumeControlStyle =
            entries.firstOrNull { it.storageValue.equals(raw, ignoreCase = true) } ?: VERTICAL_SLIDER
    }
}

/**
 * Connection and Deck UI preferences for the local PC Agent SignalR hub.
 */
data class AgentSettings(
    val host: String = EMULATOR_HOST,
    val port: Int = DEFAULT_PORT,
    val pairingToken: String = "",
    val volumeControlStyle: VolumeControlStyle = VolumeControlStyle.VERTICAL_SLIDER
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
