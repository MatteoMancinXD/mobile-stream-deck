package com.mobilestreamdeck.transport

object DeckModeIds {
    const val IDLE = "idle"
}

object CommandActions {
    const val FULL_RESET = "FullReset"
    const val GET_SYSTEM_STATS = "GetSystemStats"
    const val LOCK_SCREEN = "LockScreen"
    const val SLEEP_PC = "SleepPc"
    const val RESTART_PC = "RestartPc"
    const val SHUTDOWN_PC = "ShutdownPc"
    const val VOLUME_UP = "VolumeUp"
    const val VOLUME_DOWN = "VolumeDown"
    const val VOLUME_MUTE = "VolumeMute"
    const val SET_VOLUME = "SetVolume"
}

/**
 * Snapshot of the current PC Agent deck state.
 * Field names match the camelCase JSON serialized by MobileStreamDeck.Contracts.DeckState.
 */
data class DeckState(
    val activeModeId: String = DeckModeIds.IDLE,
    val availableModes: List<DeckModeSummary> = emptyList(),
    val buttons: List<DeckButton> = emptyList(),
    val updatedAt: String = "",
    val activeAudioDevice: AudioDeviceInfo? = null,
    val volumePercent: Int? = null,
    val isMuted: Boolean = false
) {
    fun withActiveMode(modeId: String): DeckState = copy(
        activeModeId = modeId,
        availableModes = availableModes.map { mode ->
            mode.copy(isActive = mode.id.equals(modeId, ignoreCase = true))
        }
    )
}

data class DeckModeSummary(
    val id: String = "",
    val name: String = "",
    val icon: String = "",
    val description: String? = null,
    val isActive: Boolean = false
)

data class DeckButton(
    val id: String = "",
    val label: String = "",
    val icon: String = "",
    val command: CommandRequest = CommandRequest(),
    val order: Int = 0,
    val category: String? = null,
    val accentColorHex: String? = null
)

data class CommandRequest(
    val action: String = "",
    val parameters: Map<String, String>? = null,
    val commandId: String? = null
)

data class CommandResult(
    val commandId: String = "",
    val action: String = "",
    val success: Boolean = false,
    val message: String = "",
    val errorCode: String? = null,
    val data: Map<String, Any?>? = null,
    val timestamp: String = ""
)

data class AudioDeviceInfo(
    val id: String = "",
    val name: String = "",
    val isDefault: Boolean = false
)

data class LauncherPreset(
    val id: String = "",
    val name: String = "",
    val target: String = ""
)

data class ModeDefinition(
    val id: String = "",
    val name: String = "",
    val icon: String = "",
    val description: String? = null,
    val apps: List<String> = emptyList(),
    val urls: List<String> = emptyList(),
    val spotifyPlaylistUri: String? = null,
    val usesGamingLauncher: Boolean = false
)

data class DeckConfiguration(
    val pairingToken: String = "",
    val defaultAudioDevice: String = "",
    val gamingAudioDevice: String = "",
    val selectedGamingLauncherId: String = "ubisoft",
    val launcherPresets: List<LauncherPreset> = emptyList(),
    val safetyWhitelist: List<String> = emptyList(),
    val modes: List<ModeDefinition> = emptyList()
)
