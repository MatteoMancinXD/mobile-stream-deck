package com.mobilestreamdeck.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.mobilestreamdeck.settings.AgentSettings
import com.mobilestreamdeck.settings.SettingsRepository
import com.mobilestreamdeck.settings.VolumeControlStyle
import com.mobilestreamdeck.transport.CommandActions
import com.mobilestreamdeck.transport.CommandRequest
import com.mobilestreamdeck.transport.ConnectionStatus
import com.mobilestreamdeck.transport.DeckButton
import com.mobilestreamdeck.transport.DeckConfiguration
import com.mobilestreamdeck.transport.DeckModeIds
import com.mobilestreamdeck.transport.DeckModeSummary
import com.mobilestreamdeck.transport.DeckState
import com.mobilestreamdeck.transport.DeckTransport
import com.mobilestreamdeck.transport.LauncherPreset
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.launchIn
import kotlinx.coroutines.flow.onEach
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter

data class CommandFeedback(
    val title: String,
    val message: String,
    val details: String? = null,
    val isError: Boolean = false
)

data class RecentActivityItem(
    val timestamp: String,
    val title: String,
    val outcome: String,
    val details: String? = null,
    val isError: Boolean = false
)

data class SystemStatsUi(
    val host: String,
    val agentRam: String,
    val cpus: String,
    val uptime: String,
    val activeAudioDevice: String? = null
)

data class DeckUiState(
    val settings: AgentSettings = AgentSettings(),
    val portInput: String = AgentSettings.DEFAULT_PORT.toString(),
    val connectionStatus: ConnectionStatus = ConnectionStatus.Disconnected,
    val deckState: DeckState? = null,
    val transitioningModeId: String? = null,
    val commandFeedback: CommandFeedback? = null,
    val systemStats: SystemStatsUi? = null,
    val recentActivity: List<RecentActivityItem> = emptyList(),
    val deckConfiguration: DeckConfiguration? = null,
    val selectedLauncherId: String = "",
    val isSavingConfiguration: Boolean = false,
    val pendingVolumePercent: Int? = null
) {
    val activeMode: DeckModeSummary?
        get() = deckState?.availableModes?.firstOrNull {
            it.isActive || it.id.equals(deckState.activeModeId, ignoreCase = true)
        }

    val launcherPresets: List<LauncherPreset>
        get() = deckConfiguration?.launcherPresets.orEmpty()

    val effectiveVolumePercent: Int
        get() = (pendingVolumePercent ?: deckState?.volumePercent ?: 50).coerceIn(0, 100)
}

class DeckViewModel(
    private val settingsRepository: SettingsRepository,
    private val deckTransport: DeckTransport
) : ViewModel() {

    private val initialSettings = settingsRepository.load()

    private val _uiState = MutableStateFlow(
        DeckUiState(
            settings = initialSettings,
            portInput = initialSettings.port.toString()
        )
    )
    val uiState: StateFlow<DeckUiState> = _uiState.asStateFlow()
    private var volumeDebounceJob: Job? = null

    init {
        deckTransport.connectionStatus
            .onEach { status ->
                _uiState.update { it.copy(connectionStatus = status) }
                if (status == ConnectionStatus.Connected) {
                    loadConfiguration()
                } else if (status == ConnectionStatus.Disconnected || status is ConnectionStatus.AuthError) {
                    _uiState.update { it.copy(deckConfiguration = null, selectedLauncherId = "") }
                }
            }
            .launchIn(viewModelScope)

        deckTransport.deckState
            .onEach { state ->
                _uiState.update {
                    it.copy(
                        deckState = state,
                        pendingVolumePercent = if (volumeDebounceJob?.isActive == true) it.pendingVolumePercent else null
                    )
                }
            }
            .launchIn(viewModelScope)
    }

    fun updateHost(host: String) {
        _uiState.update { state ->
            state.copy(settings = state.settings.copy(host = host))
        }
    }

    fun updatePort(portText: String) {
        val digitsOnly = portText.filter { it.isDigit() }
        val parsedPort = digitsOnly.toIntOrNull()?.coerceIn(1, 65535)
        _uiState.update { state ->
            val effectivePort = parsedPort ?: AgentSettings.DEFAULT_PORT
            state.copy(
                portInput = digitsOnly,
                settings = state.settings.copy(port = effectivePort)
            )
        }
    }

    fun updatePairingToken(token: String) {
        _uiState.update { state ->
            state.copy(settings = state.settings.copy(pairingToken = token))
        }
    }

    fun setVolumeControlStyle(style: VolumeControlStyle) {
        var updatedSettings: AgentSettings? = null
        _uiState.update { state ->
            val next = state.settings.copy(volumeControlStyle = style)
            updatedSettings = next
            state.copy(settings = next)
        }
        updatedSettings?.let(settingsRepository::save)
    }

    fun setVolumeSliderLevel(level: Int) {
        val clamped = level.coerceIn(0, 100)
        _uiState.update { it.copy(pendingVolumePercent = clamped) }
        volumeDebounceJob?.cancel()
        volumeDebounceJob = viewModelScope.launch {
            delay(VOLUME_DEBOUNCE_MS)
            dispatchCommand(
                title = "Volume $clamped%",
                request = CommandRequest(
                    action = CommandActions.SET_VOLUME,
                    parameters = mapOf("level" to clamped.toString())
                )
            ) { state, _ ->
                state.copy(pendingVolumePercent = null)
            }
        }
    }

    fun toggleMute() {
        dispatchCommand(
            title = "Mute",
            request = CommandRequest(action = CommandActions.VOLUME_MUTE)
        )
    }

    fun applyEmulatorPreset() {
        _uiState.update { state ->
            val preset = state.settings.withEmulatorPreset()
            state.copy(
                settings = preset,
                portInput = preset.port.toString()
            )
        }
    }

    fun saveAndConnect() {
        val current = _uiState.value.settings
        _uiState.update { it.copy(portInput = current.port.toString()) }
        settingsRepository.save(current)
        viewModelScope.launch {
            deckTransport.connect(current)
        }
    }

    fun connect() {
        val current = _uiState.value.settings
        viewModelScope.launch {
            deckTransport.connect(current)
        }
    }

    fun disconnect() {
        viewModelScope.launch {
            deckTransport.disconnect()
        }
    }

    fun selectMode(modeId: String) {
        if (_uiState.value.transitioningModeId != null) return
        _uiState.update { it.copy(transitioningModeId = modeId, commandFeedback = null) }
        viewModelScope.launch {
            try {
                val updated = deckTransport.setMode(modeId)
                val modeName = updated.availableModes
                    .firstOrNull { it.id.equals(updated.activeModeId, ignoreCase = true) }
                    ?.name ?: updated.activeModeId
                val activity = RecentActivityItem(
                    timestamp = formatActivityTimestamp(updated.updatedAt),
                    title = "Mode: $modeName",
                    outcome = "Success",
                    details = updated.activeAudioDevice?.let { "Audio: ${it.name}" },
                    isError = false
                )
                _uiState.update {
                    it.copy(
                        transitioningModeId = null,
                        deckState = updated,
                        recentActivity = prependActivity(it.recentActivity, activity)
                    )
                }
            } catch (error: Throwable) {
                recordFailure(
                    title = "Mode Transition",
                    message = error.message ?: "Mode Transition failed.",
                    clearTransition = true
                )
            }
        }
    }

    fun executeQuickAction(button: DeckButton) {
        val isStatsRequest = button.command.action.equals(CommandActions.GET_SYSTEM_STATS, ignoreCase = true)
        dispatchCommand(
            title = button.label,
            request = button.command
        ) { state, result ->
            if (isStatsRequest) {
                state.copy(
                    systemStats = buildSystemStatsUi(result.data, state.deckState?.activeAudioDevice?.name)
                )
            } else {
                state
            }
        }
    }

    fun executeFullReset() {
        dispatchCommand(
            title = "CHIUDI TUTTO",
            request = CommandRequest(action = CommandActions.FULL_RESET)
        ) { state, _ ->
            state.copy(
                deckState = state.deckState?.withActiveMode(DeckModeIds.IDLE)
            )
        }
    }

    private fun dispatchCommand(
        title: String,
        request: CommandRequest,
        onSuccessState: (DeckUiState, com.mobilestreamdeck.transport.CommandResult) -> DeckUiState = { state, _ -> state }
    ) {
        viewModelScope.launch {
            try {
                val result = deckTransport.executeCommand(request)
                val formattedData = formatCommandDetails(result.data)
                val summaryDetails = listOfNotNull(
                    result.message.takeIf { it.isNotBlank() },
                    formattedData
                ).joinToString(" • ").ifBlank { null }
                val activity = RecentActivityItem(
                    timestamp = formatActivityTimestamp(result.timestamp),
                    title = title,
                    outcome = if (result.success) "Success" else "Failed",
                    details = summaryDetails,
                    isError = !result.success
                )
                _uiState.update { state ->
                    val nextState = if (result.success) onSuccessState(state, result) else state
                    nextState.copy(
                        commandFeedback = if (result.success) {
                            null
                        } else {
                            CommandFeedback(
                                title = title,
                                message = result.message.ifBlank { "Command failed" },
                                details = formattedData,
                                isError = true
                            )
                        },
                        recentActivity = prependActivity(state.recentActivity, activity)
                    )
                }
            } catch (error: Throwable) {
                recordFailure(
                    title = title,
                    message = error.message ?: "Command dispatch failed."
                )
            }
        }
    }

    fun dismissFeedback() {
        _uiState.update { it.copy(commandFeedback = null) }
    }

    fun dismissSystemStats() {
        _uiState.update { it.copy(systemStats = null) }
    }

    fun selectLauncherPreset(presetId: String) {
        _uiState.update { it.copy(selectedLauncherId = presetId) }
    }

    fun saveLauncherPreset() {
        val currentConfig = _uiState.value.deckConfiguration ?: return
        val chosenId = _uiState.value.selectedLauncherId.ifBlank { currentConfig.selectedGamingLauncherId }
        _uiState.update { it.copy(isSavingConfiguration = true) }
        viewModelScope.launch {
            try {
                val saved = deckTransport.updateConfiguration(
                    currentConfig.copy(selectedGamingLauncherId = chosenId)
                )
                val presetName = saved.launcherPresets
                    .firstOrNull { it.id.equals(saved.selectedGamingLauncherId, ignoreCase = true) }
                    ?.name ?: saved.selectedGamingLauncherId
                _uiState.update {
                    it.copy(
                        deckConfiguration = saved,
                        selectedLauncherId = saved.selectedGamingLauncherId,
                        isSavingConfiguration = false,
                        commandFeedback = CommandFeedback(
                            title = "Launcher Preset",
                            message = "$presetName saved (applies on next Gaming activation)."
                        )
                    )
                }
            } catch (error: Throwable) {
                _uiState.update {
                    it.copy(
                        isSavingConfiguration = false,
                        commandFeedback = CommandFeedback(
                            title = "Launcher Preset",
                            message = error.message ?: "Failed to save Deck Configuration.",
                            isError = true
                        )
                    )
                }
            }
        }
    }

    private fun loadConfiguration() {
        viewModelScope.launch {
            runCatching { deckTransport.getConfiguration() }
                .onSuccess { config ->
                    _uiState.update {
                        it.copy(
                            deckConfiguration = config,
                            selectedLauncherId = config.selectedGamingLauncherId
                        )
                    }
                }
        }
    }

    private fun recordFailure(
        title: String,
        message: String,
        clearTransition: Boolean = false
    ) {
        val activity = RecentActivityItem(
            timestamp = formatActivityTimestamp(null),
            title = title,
            outcome = "Failed",
            details = message,
            isError = true
        )
        _uiState.update {
            it.copy(
                transitioningModeId = if (clearTransition) null else it.transitioningModeId,
                commandFeedback = CommandFeedback(
                    title = title,
                    message = message,
                    isError = true
                ),
                recentActivity = prependActivity(it.recentActivity, activity)
            )
        }
    }

    private fun prependActivity(
        existing: List<RecentActivityItem>,
        item: RecentActivityItem
    ): List<RecentActivityItem> = (listOf(item) + existing).take(MAX_RECENT_ACTIVITY)

    private fun formatActivityTimestamp(rawTimestamp: String?): String {
        val instant = rawTimestamp
            ?.takeIf { it.isNotBlank() }
            ?.let { runCatching { Instant.parse(it) }.getOrNull() }
            ?: Instant.now()
        return ACTIVITY_TIME_FORMATTER.format(instant.atZone(ZoneId.systemDefault()))
    }

    private fun formatCommandDetails(data: Map<String, Any?>?): String? {
        if (data.isNullOrEmpty()) return null
        val machine = data["machineName"]
        val memory = data["agentMemoryMb"]
        val cpus = data["processorCount"]
        val uptime = data["uptimeMinutes"]
        if (machine != null || memory != null || cpus != null || uptime != null) {
            return listOfNotNull(
                machine?.let { "Host: $it" },
                memory?.let { "Agent RAM: $it MB" },
                cpus?.let { "CPUs: $it" },
                uptime?.let { "Uptime: $it min" }
            ).joinToString(" • ")
        }
        return data.entries.joinToString(" • ") { (k, v) -> "$k: $v" }
    }

    private fun buildSystemStatsUi(
        data: Map<String, Any?>?,
        fallbackAudioDevice: String?
    ): SystemStatsUi {
        val host = data?.get("machineName")?.toString()?.takeIf { it.isNotBlank() } ?: "Unknown"
        val agentRam = formatMetricNumber(data?.get("agentMemoryMb"))?.let { "$it MB" } ?: "—"
        val cpus = formatWholeNumber(data?.get("processorCount")) ?: "—"
        val uptime = formatUptime(data?.get("uptimeMinutes"))
        val audio = data?.get("activeAudioDevice")?.toString()?.takeIf { it.isNotBlank() }
            ?: fallbackAudioDevice?.takeIf { it.isNotBlank() }
        return SystemStatsUi(
            host = host,
            agentRam = agentRam,
            cpus = cpus,
            uptime = uptime,
            activeAudioDevice = audio
        )
    }

    private fun formatMetricNumber(raw: Any?): String? {
        val number = (raw as? Number)?.toDouble() ?: raw?.toString()?.toDoubleOrNull() ?: return null
        return if (number % 1.0 == 0.0) number.toLong().toString() else String.format(java.util.Locale.US, "%.1f", number)
    }

    private fun formatWholeNumber(raw: Any?): String? {
        val number = (raw as? Number)?.toDouble() ?: raw?.toString()?.toDoubleOrNull() ?: return null
        return kotlin.math.round(number).toLong().toString()
    }

    private fun formatUptime(raw: Any?): String {
        val minutes = (raw as? Number)?.toDouble() ?: raw?.toString()?.toDoubleOrNull() ?: return "—"
        val totalMinutes = kotlin.math.round(minutes).toLong().coerceAtLeast(0L)
        val hours = totalMinutes / 60L
        val mins = totalMinutes % 60L
        return if (hours > 0L) "${hours}h ${mins}m" else "${mins}m"
    }

    override fun onCleared() {
        super.onCleared()
        kotlinx.coroutines.CoroutineScope(kotlinx.coroutines.Dispatchers.IO).launch {
            deckTransport.disconnect()
        }
    }

    private companion object {
        const val MAX_RECENT_ACTIVITY = 10
        const val VOLUME_DEBOUNCE_MS = 80L
        val ACTIVITY_TIME_FORMATTER: DateTimeFormatter = DateTimeFormatter.ofPattern("HH:mm:ss")
    }
}
