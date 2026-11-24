package com.mobilestreamdeck.transport

import com.microsoft.signalr.HubConnection
import com.microsoft.signalr.HubConnectionBuilder
import com.microsoft.signalr.HubConnectionState
import com.mobilestreamdeck.settings.AgentSettings
import io.reactivex.rxjava3.core.Single
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

/**
 * Live SignalR [DeckTransport] connecting to the PC Agent's `/hubs/deck` hub.
 * Authenticates via `PairingTokenMiddleware` using both Bearer `accessTokenProvider`
 * and the `X-Pairing-Token` header.
 */
class SignalRDeckTransport(
    private val ioDispatcher: CoroutineDispatcher = Dispatchers.IO
) : DeckTransport {

    private val _connectionStatus = MutableStateFlow<ConnectionStatus>(ConnectionStatus.Disconnected)
    override val connectionStatus: StateFlow<ConnectionStatus> = _connectionStatus.asStateFlow()

    private val _deckState = MutableStateFlow<DeckState?>(null)
    override val deckState: StateFlow<DeckState?> = _deckState.asStateFlow()

    private val scope = CoroutineScope(SupervisorJob() + ioDispatcher)

    @Volatile
    private var hubConnection: HubConnection? = null

    @Volatile
    private var activeJob: Job? = null

    @Volatile
    private var lastSettings: AgentSettings? = null

    @Volatile
    private var manualDisconnect = false

    override suspend fun connect(settings: AgentSettings) {
        manualDisconnect = false
        lastSettings = settings
        activeJob?.cancel()
        stopCurrentConnection()

        val host = settings.host.trim()
        if (host.isEmpty()) {
            _connectionStatus.value = ConnectionStatus.Error("PC Agent host cannot be empty.")
            return
        }

        val token = settings.pairingToken.trim()
        if (token.isEmpty()) {
            _connectionStatus.value = ConnectionStatus.AuthError("Pairing Token is required.")
            return
        }

        val job = scope.launch {
            openConnection(settings, token)
        }
        activeJob = job
        job.join()
    }

    override suspend fun disconnect() {
        manualDisconnect = true
        activeJob?.cancel()
        activeJob = null
        kotlinx.coroutines.withContext(ioDispatcher) {
            stopCurrentConnection()
        }
        _connectionStatus.value = ConnectionStatus.Disconnected
    }

    override suspend fun setMode(modeId: String): DeckState =
        kotlinx.coroutines.withContext(ioDispatcher) {
            val connection = requireConnectedHub()
            val updated = connection.invoke(DeckState::class.java, "SetMode", modeId).blockingGet()
            _deckState.value = updated
            updated
        }

    override suspend fun executeCommand(request: CommandRequest): CommandResult =
        kotlinx.coroutines.withContext(ioDispatcher) {
            val connection = requireConnectedHub()
            connection.invoke(CommandResult::class.java, "ExecuteCommand", request).blockingGet()
        }

    override suspend fun getConfiguration(): DeckConfiguration =
        kotlinx.coroutines.withContext(ioDispatcher) {
            val connection = requireConnectedHub()
            connection.invoke(DeckConfiguration::class.java, "GetConfiguration").blockingGet()
        }

    override suspend fun updateConfiguration(configuration: DeckConfiguration): DeckConfiguration =
        kotlinx.coroutines.withContext(ioDispatcher) {
            val connection = requireConnectedHub()
            connection.invoke(DeckConfiguration::class.java, "UpdateConfiguration", configuration).blockingGet()
        }

    private fun requireConnectedHub(): HubConnection {
        val connection = hubConnection
        if (connection == null || connection.connectionState != HubConnectionState.CONNECTED) {
            throw IllegalStateException("Not connected to PC Agent.")
        }
        return connection
    }

    private suspend fun openConnection(settings: AgentSettings, token: String) {
        _connectionStatus.value = ConnectionStatus.Connecting
        _deckState.value = null

        val connection = HubConnectionBuilder.create(settings.hubUrl())
            .withAccessTokenProvider(Single.defer { Single.just(token) })
            .withHeader("X-Pairing-Token", token)
            .build()

        connection.on(
            "DeckStateChanged",
            { state -> _deckState.value = state },
            DeckState::class.java
        )

        connection.onClosed { error ->
            if (hubConnection === connection) {
                hubConnection = null
                if (manualDisconnect || error == null) {
                    _connectionStatus.value = ConnectionStatus.Disconnected
                } else {
                    val mapped = mapThrowableToStatus(error)
                    _connectionStatus.value = mapped
                    if (mapped !is ConnectionStatus.AuthError) {
                        scheduleReconnect()
                    }
                }
            }
        }

        hubConnection = connection

        try {
            connection.start().blockingAwait()
            _connectionStatus.value = ConnectionStatus.Connected

            if (_deckState.value == null && connection.connectionState == HubConnectionState.CONNECTED) {
                val fetched = runCatching {
                    connection.invoke(DeckState::class.java, "GetDeckState").blockingGet()
                }.getOrNull()
                if (fetched != null) {
                    _deckState.value = fetched
                }
            }
        } catch (cancelled: CancellationException) {
            runCatching { connection.stop().blockingAwait() }
            if (hubConnection === connection) {
                hubConnection = null
            }
            throw cancelled
        } catch (throwable: Throwable) {
            _connectionStatus.value = mapThrowableToStatus(throwable)
            runCatching { connection.stop().blockingAwait() }
            if (hubConnection === connection) {
                hubConnection = null
            }
        }
    }

    private fun scheduleReconnect() {
        val settings = lastSettings ?: return
        val token = settings.pairingToken.trim()
        if (token.isEmpty() || manualDisconnect) return

        activeJob?.cancel()
        activeJob = scope.launch {
            for (attempt in 1..MAX_RECONNECT_ATTEMPTS) {
                if (!isActive || manualDisconnect) return@launch
                _connectionStatus.value = ConnectionStatus.Connecting
                delay(RECONNECT_DELAY_MS * attempt)
                if (!isActive || manualDisconnect) return@launch

                openConnection(settings, token)
                if (_connectionStatus.value == ConnectionStatus.Connected ||
                    _connectionStatus.value is ConnectionStatus.AuthError
                ) {
                    return@launch
                }
            }
        }
    }

    private fun stopCurrentConnection() {
        val existing = hubConnection
        hubConnection = null
        if (existing != null) {
            runCatching { existing.stop().blockingAwait() }
        }
    }

    internal companion object {
        private const val MAX_RECONNECT_ATTEMPTS = 3
        private const val RECONNECT_DELAY_MS = 2_000L

        fun mapThrowableToStatus(throwable: Throwable): ConnectionStatus {
            val chain = generateSequence(throwable) { it.cause }
            val messages = chain.mapNotNull { it.message }.joinToString(" | ")
            val isUnauthorized = messages.contains("401") ||
                messages.contains("Unauthorized", ignoreCase = true)

            return if (isUnauthorized) {
                ConnectionStatus.AuthError("Invalid Pairing Token (401 Unauthorized)")
            } else {
                val detail = chain.lastOrNull()?.message
                    ?: throwable.message
                    ?: "Connection failed"
                ConnectionStatus.Error(detail)
            }
        }
    }
}
