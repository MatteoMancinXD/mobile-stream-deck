package com.mobilestreamdeck.transport

import com.mobilestreamdeck.settings.AgentSettings
import kotlinx.coroutines.flow.StateFlow

sealed interface ConnectionStatus {
    data object Disconnected : ConnectionStatus
    data object Connecting : ConnectionStatus
    data object Connected : ConnectionStatus
    data class AuthError(val message: String) : ConnectionStatus
    data class Error(val message: String) : ConnectionStatus
}

/**
 * Transport abstraction for connecting to the PC Agent and receiving live [DeckState] updates.
 */
interface DeckTransport {
    val connectionStatus: StateFlow<ConnectionStatus>
    val deckState: StateFlow<DeckState?>

    suspend fun connect(settings: AgentSettings)
    suspend fun disconnect()
    suspend fun setMode(modeId: String): DeckState
    suspend fun executeCommand(request: CommandRequest): CommandResult
    suspend fun getConfiguration(): DeckConfiguration
    suspend fun updateConfiguration(configuration: DeckConfiguration): DeckConfiguration
}
