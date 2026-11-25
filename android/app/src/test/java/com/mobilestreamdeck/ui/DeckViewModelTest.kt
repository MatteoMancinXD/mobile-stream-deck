package com.mobilestreamdeck.ui

import com.mobilestreamdeck.settings.AgentSettings
import com.mobilestreamdeck.settings.SettingsRepository
import com.mobilestreamdeck.settings.VolumeControlStyle
import com.mobilestreamdeck.transport.AudioDeviceInfo
import com.mobilestreamdeck.transport.CommandActions
import com.mobilestreamdeck.transport.CommandRequest
import com.mobilestreamdeck.transport.CommandResult
import com.mobilestreamdeck.transport.ConnectionStatus
import com.mobilestreamdeck.transport.DeckButton
import com.mobilestreamdeck.transport.DeckConfiguration
import com.mobilestreamdeck.transport.DeckModeSummary
import com.mobilestreamdeck.transport.DeckState
import com.mobilestreamdeck.transport.DeckTransport
import com.mobilestreamdeck.transport.LauncherPreset
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.advanceUntilIdle
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

@OptIn(ExperimentalCoroutinesApi::class)
class DeckViewModelTest {

    private val testDispatcher = StandardTestDispatcher()

    @Before
    fun setUp() {
        Dispatchers.setMain(testDispatcher)
    }

    @After
    fun tearDown() {
        Dispatchers.resetMain()
    }

    @Test
    fun `connect transitions to Connected and loads active Mode and buttons from DeckState`() = runTest(testDispatcher) {
        val sampleState = DeckState(
            activeModeId = "dev",
            availableModes = listOf(
                DeckModeSummary(id = "idle", name = "Idle", icon = "home", isActive = false),
                DeckModeSummary(id = "dev", name = "DEV", icon = "code", description = "Coding workspace", isActive = true)
            ),
            buttons = listOf(
                DeckButton(
                    id = "btn-vol-up",
                    label = "Volume +",
                    icon = "volume_up",
                    command = CommandRequest(action = "VolumeUp"),
                    order = 1
                )
            ),
            updatedAt = "2026-11-24T16:00:00Z",
            activeAudioDevice = AudioDeviceInfo(id = "spk-1", name = "Desktop Speakers", isDefault = true)
        )
        val transport = FakeDeckTransport(
            onConnect = {
                emitStatus(ConnectionStatus.Connecting)
                emitStatus(ConnectionStatus.Connected)
                emitDeckState(sampleState)
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "valid-token"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()

        val ui = viewModel.uiState.value
        assertEquals(ConnectionStatus.Connected, ui.connectionStatus)
        assertEquals("dev", ui.deckState?.activeModeId)
        assertEquals("DEV", ui.activeMode?.name)
        assertEquals(1, ui.deckState?.buttons?.size)
        assertEquals("Volume +", ui.deckState?.buttons?.first()?.label)
    }

    @Test
    fun `connect with invalid pairing token transitions to AuthError`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport(
            onConnect = { settings ->
                emitStatus(ConnectionStatus.Connecting)
                if (settings.pairingToken != "expected-secret") {
                    emitStatus(ConnectionStatus.AuthError("Invalid Pairing Token (401)"))
                }
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "wrong-token"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()

        val status = viewModel.uiState.value.connectionStatus
        assertTrue(status is ConnectionStatus.AuthError)
        assertEquals("Invalid Pairing Token (401)", (status as ConnectionStatus.AuthError).message)
        assertNull(viewModel.uiState.value.deckState)
    }

    @Test
    fun `disconnect transitions back to Disconnected`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport(
            onConnect = {
                emitStatus(ConnectionStatus.Connected)
            },
            onDisconnect = {
                emitStatus(ConnectionStatus.Disconnected)
            }
        )
        val repo = FakeSettingsRepository(AgentSettings())
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()
        assertEquals(ConnectionStatus.Connected, viewModel.uiState.value.connectionStatus)

        viewModel.disconnect()
        advanceUntilIdle()
        assertEquals(ConnectionStatus.Disconnected, viewModel.uiState.value.connectionStatus)
    }

    @Test
    fun `saveAndConnect persists updated settings and connects with them`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport(
            onConnect = { emitStatus(ConnectionStatus.Connected) }
        )
        val repo = FakeSettingsRepository(AgentSettings())
        val viewModel = DeckViewModel(repo, transport)

        viewModel.updateHost("192.168.1.99")
        viewModel.updatePort("5284")
        viewModel.updatePairingToken("lan-token")
        viewModel.saveAndConnect()
        advanceUntilIdle()

        val saved = repo.load()
        assertEquals("192.168.1.99", saved.host)
        assertEquals(5284, saved.port)
        assertEquals("lan-token", saved.pairingToken)
        assertEquals(saved, transport.lastConnectedSettings)
    }

    @Test
    fun `applyEmulatorPreset sets 10_0_2_2 and 5284`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport()
        val repo = FakeSettingsRepository(AgentSettings(host = "192.168.1.50", port = 9000, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.applyEmulatorPreset()

        val settings = viewModel.uiState.value.settings
        assertEquals("10.0.2.2", settings.host)
        assertEquals(5284, settings.port)
        assertEquals("tok", settings.pairingToken)
    }

    @Test
    fun `connect exposes Connecting and Error states on transport failure`() = runTest(testDispatcher) {
        val observedStatuses = mutableListOf<ConnectionStatus>()
        val transport = FakeDeckTransport(
            onConnect = {
                emitStatus(ConnectionStatus.Connecting)
                observedStatuses += ConnectionStatus.Connecting
                emitStatus(ConnectionStatus.Error("Connection refused"))
                observedStatuses += ConnectionStatus.Error("Connection refused")
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()

        assertEquals(
            listOf(ConnectionStatus.Connecting, ConnectionStatus.Error("Connection refused")),
            observedStatuses
        )
        assertEquals(ConnectionStatus.Error("Connection refused"), viewModel.uiState.value.connectionStatus)
    }

    @Test
    fun `selectMode shows transition progress and updates active Mode when DeckStateChanged arrives`() = runTest(testDispatcher) {
        val devState = DeckState(
            activeModeId = "dev",
            availableModes = listOf(
                DeckModeSummary(id = "idle", name = "Idle", icon = "home", isActive = false),
                DeckModeSummary(id = "gaming", name = "Gaming", icon = "sports_esports", isActive = false),
                DeckModeSummary(id = "dev", name = "DEV", icon = "code", isActive = true),
                DeckModeSummary(id = "studio", name = "Studio", icon = "school", isActive = false)
            )
        )
        val pendingMode = kotlinx.coroutines.CompletableDeferred<DeckState>()
        val transport = FakeDeckTransport(
            onConnect = {
                emitStatus(ConnectionStatus.Connected)
                emitDeckState(
                    devState.copy(
                        activeModeId = "idle",
                        availableModes = devState.availableModes.map { it.copy(isActive = it.id == "idle") }
                    )
                )
            },
            onSetMode = { modeId ->
                assertEquals("dev", modeId)
                val updated = pendingMode.await()
                emitDeckState(updated)
                updated
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()

        viewModel.selectMode("dev")
        kotlinx.coroutines.yield()

        assertEquals("dev", viewModel.uiState.value.transitioningModeId)

        pendingMode.complete(devState)
        advanceUntilIdle()

        assertNull(viewModel.uiState.value.transitioningModeId)
        assertEquals("dev", viewModel.uiState.value.deckState?.activeModeId)
        assertEquals("DEV", viewModel.uiState.value.activeMode?.name)
    }

    @Test
    fun `executeQuickAction records recent activity with stats details and does not set success banner`() = runTest(testDispatcher) {
        val dispatched = mutableListOf<CommandRequest>()
        val transport = FakeDeckTransport(
            onExecuteCommand = { request ->
                dispatched += request
                CommandResult(
                    commandId = "cmd-1",
                    action = request.action,
                    success = true,
                    message = "System stats for WORKSTATION-1",
                    data = mapOf(
                        "machineName" to "WORKSTATION-1",
                        "agentMemoryMb" to 42.5,
                        "processorCount" to 16,
                        "uptimeMinutes" to 125.0
                    ),
                    timestamp = "2026-11-25T10:00:00Z"
                )
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        val statsButton = DeckButton(
            id = "sys-stats",
            label = "System Stats",
            icon = "monitoring",
            command = CommandRequest(action = "GetSystemStats"),
            order = 90
        )

        viewModel.executeQuickAction(statsButton)
        advanceUntilIdle()

        assertEquals(listOf(statsButton.command), dispatched)
        assertNull(viewModel.uiState.value.commandFeedback)

        val history = viewModel.uiState.value.recentActivity
        assertEquals(1, history.size)
        val entry = history.first()
        assertEquals("System Stats", entry.title)
        assertEquals("Success", entry.outcome)
        assertEquals(false, entry.isError)
        assertTrue(entry.timestamp.isNotBlank())
        assertTrue(entry.details?.contains("WORKSTATION-1") == true)
        assertTrue(entry.details?.contains("42.5") == true)
    }

    @Test
    fun `executeQuickAction caps recent activity at 10 items with newest first`() = runTest(testDispatcher) {
        var counter = 0
        val transport = FakeDeckTransport(
            onExecuteCommand = { request ->
                counter++
                CommandResult(
                    commandId = "cmd-$counter",
                    action = request.action,
                    success = true,
                    message = "Done $counter",
                    timestamp = "2026-11-25T10:00:${counter.toString().padStart(2, '0')}Z"
                )
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        repeat(12) { index ->
            val num = index + 1
            viewModel.executeQuickAction(
                DeckButton(
                    id = "btn-$num",
                    label = "Action $num",
                    icon = "bolt",
                    command = CommandRequest(action = "Action$num"),
                    order = num
                )
            )
        }
        advanceUntilIdle()

        val history = viewModel.uiState.value.recentActivity
        assertEquals(10, history.size)
        assertEquals("Action 12", history.first().title)
        assertEquals("Action 3", history.last().title)
    }

    @Test
    fun `executeQuickAction surfaces error feedback when command fails`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport(
            onExecuteCommand = { request ->
                CommandResult(
                    commandId = "cmd-2",
                    action = request.action,
                    success = false,
                    message = "Audio device unavailable",
                    errorCode = "AUDIO_FAILED"
                )
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        val cleanButton = DeckButton(
            id = "sys-clean",
            label = "Clean",
            icon = "cleaning_services",
            command = CommandRequest(action = "Clean"),
            order = 80
        )

        viewModel.executeQuickAction(cleanButton)
        advanceUntilIdle()

        val feedback = viewModel.uiState.value.commandFeedback
        assertEquals(true, feedback?.isError)
        assertEquals("Clean", feedback?.title)
        assertEquals("Audio device unavailable", feedback?.message)
    }

    @Test
    fun `connect loads DeckConfiguration and saveLauncherPreset updates Gaming launcher without interrupting active Mode`() = runTest(testDispatcher) {
        val initialConfig = DeckConfiguration(
            pairingToken = "tok",
            selectedGamingLauncherId = "ubisoft",
            launcherPresets = listOf(
                LauncherPreset("ubisoft", "Ubisoft Connect", "uplay://"),
                LauncherPreset("steam", "Steam", "steam://open/main"),
                LauncherPreset("epic", "Epic Games", "com.epicgames.launcher://")
            )
        )
        var savedConfig: DeckConfiguration? = null
        var setModeCalls = 0
        val transport = FakeDeckTransport(
            onConnect = {
                emitStatus(ConnectionStatus.Connected)
                emitDeckState(
                    DeckState(
                        activeModeId = "gaming",
                        availableModes = listOf(
                            DeckModeSummary(id = "gaming", name = "Gaming", icon = "sports_esports", isActive = true)
                        )
                    )
                )
            },
            onSetMode = { modeId ->
                setModeCalls++
                DeckState(activeModeId = modeId)
            },
            onGetConfiguration = { initialConfig },
            onUpdateConfiguration = { updated ->
                savedConfig = updated
                updated
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()

        assertEquals(3, viewModel.uiState.value.launcherPresets.size)
        assertEquals("ubisoft", viewModel.uiState.value.selectedLauncherId)

        viewModel.selectLauncherPreset("steam")
        assertEquals("steam", viewModel.uiState.value.selectedLauncherId)

        viewModel.saveLauncherPreset()
        advanceUntilIdle()

        assertEquals("steam", savedConfig?.selectedGamingLauncherId)
        assertEquals("steam", viewModel.uiState.value.deckConfiguration?.selectedGamingLauncherId)
        assertEquals("gaming", viewModel.uiState.value.deckState?.activeModeId)
        assertEquals(0, setModeCalls)
        assertEquals(false, viewModel.uiState.value.isSavingConfiguration)
        assertEquals(false, viewModel.uiState.value.commandFeedback?.isError)
    }

    @Test
    fun `executeFullReset dispatches FullReset command, shows feedback, and transitions Deck to Idle`() = runTest(testDispatcher) {
        val dispatched = mutableListOf<CommandRequest>()
        val transport = FakeDeckTransport(
            onConnect = {
                emitStatus(ConnectionStatus.Connected)
                emitDeckState(
                    DeckState(
                        activeModeId = "gaming",
                        availableModes = listOf(
                            DeckModeSummary("idle", "Idle", "home", isActive = false),
                            DeckModeSummary("gaming", "Gaming", "sports_esports", isActive = true)
                        )
                    )
                )
            },
            onExecuteCommand = { request ->
                dispatched += request
                CommandResult(
                    commandId = "cmd-reset",
                    action = request.action,
                    success = true,
                    message = "Full Reset completed: all apps closed and Deck returned to Idle."
                )
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()

        viewModel.executeFullReset()
        advanceUntilIdle()

        assertEquals(listOf(CommandRequest(action = "FullReset")), dispatched)
        val ui = viewModel.uiState.value
        assertEquals("idle", ui.deckState?.activeModeId)
        assertEquals("Idle", ui.activeMode?.name)
        assertNull(ui.commandFeedback)
        val entry = ui.recentActivity.firstOrNull()
        assertEquals("CHIUDI TUTTO", entry?.title)
        assertEquals("Success", entry?.outcome)
        assertEquals(false, entry?.isError)
        assertTrue(entry?.details?.contains("Full Reset completed") == true)
    }

    @Test
    fun `executeQuickAction GetSystemStats populates systemStats popup state with formatted metrics and active audio`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport(
            onConnect = {
                emitStatus(ConnectionStatus.Connected)
                emitDeckState(
                    DeckState(
                        activeModeId = "dev",
                        activeAudioDevice = AudioDeviceInfo(id = "spk-1", name = "Desktop Speakers", isDefault = true)
                    )
                )
            },
            onExecuteCommand = { request ->
                CommandResult(
                    commandId = "cmd-stats",
                    action = request.action,
                    success = true,
                    message = "System stats for WORKSTATION-1",
                    data = mapOf(
                        "machineName" to "WORKSTATION-1",
                        "agentMemoryMb" to 42.5,
                        "processorCount" to 16.0,
                        "uptimeMinutes" to 125.0
                    ),
                    timestamp = "2026-11-25T10:00:00Z"
                )
            }
        )
        val repo = FakeSettingsRepository(AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"))
        val viewModel = DeckViewModel(repo, transport)

        viewModel.connect()
        advanceUntilIdle()

        val statsButton = DeckButton(
            id = "sys-stats",
            label = "System Stats",
            icon = "monitoring",
            command = CommandRequest(action = "GetSystemStats"),
            order = 90
        )

        viewModel.executeQuickAction(statsButton)
        advanceUntilIdle()

        val stats = viewModel.uiState.value.systemStats
        assertEquals(
            SystemStatsUi(
                host = "WORKSTATION-1",
                agentRam = "42.5 MB",
                cpus = "16",
                uptime = "2h 5m",
                activeAudioDevice = "Desktop Speakers"
            ),
            stats
        )
        assertEquals(1, viewModel.uiState.value.recentActivity.size)
        assertNull(viewModel.uiState.value.commandFeedback)
    }

    @Test
    fun `dismissSystemStats clears popup while keeping recentActivity`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport(
            onExecuteCommand = { request ->
                CommandResult(
                    commandId = "cmd-stats",
                    action = request.action,
                    success = true,
                    message = "System stats for WORKSTATION-1",
                    data = mapOf(
                        "machineName" to "WORKSTATION-1",
                        "agentMemoryMb" to 42.5,
                        "processorCount" to 16,
                        "uptimeMinutes" to 125.0
                    ),
                    timestamp = "2026-11-25T10:00:00Z"
                )
            }
        )
        val viewModel = DeckViewModel(FakeSettingsRepository(AgentSettings()), transport)
        val statsButton = DeckButton(
            id = "sys-stats",
            label = "System Stats",
            icon = "monitoring",
            command = CommandRequest(action = "GetSystemStats"),
            order = 90
        )

        viewModel.executeQuickAction(statsButton)
        advanceUntilIdle()
        assertTrue(viewModel.uiState.value.systemStats != null)

        viewModel.dismissSystemStats()

        assertNull(viewModel.uiState.value.systemStats)
        assertEquals(1, viewModel.uiState.value.recentActivity.size)
    }

    @Test
    fun `executeQuickAction GetSystemStats failure shows error feedback without opening stats popup`() = runTest(testDispatcher) {
        val transport = FakeDeckTransport(
            onExecuteCommand = {
                throw IllegalStateException("Connection lost")
            }
        )
        val viewModel = DeckViewModel(FakeSettingsRepository(AgentSettings()), transport)
        val statsButton = DeckButton(
            id = "sys-stats",
            label = "System Stats",
            icon = "monitoring",
            command = CommandRequest(action = "GetSystemStats"),
            order = 90
        )

        viewModel.executeQuickAction(statsButton)
        advanceUntilIdle()

        val ui = viewModel.uiState.value
        assertNull(ui.systemStats)
        assertEquals(true, ui.commandFeedback?.isError)
        assertEquals("System Stats", ui.commandFeedback?.title)
        assertEquals("Connection lost", ui.commandFeedback?.message)
        assertEquals(1, ui.recentActivity.size)
        assertTrue(ui.recentActivity.first().isError)
    }

    @Test
    fun `setVolumeControlStyle updates state and persists preference`() = runTest(testDispatcher) {
        val repo = FakeSettingsRepository(AgentSettings())
        val viewModel = DeckViewModel(repo, FakeDeckTransport())

        assertEquals(VolumeControlStyle.VERTICAL_SLIDER, viewModel.uiState.value.settings.volumeControlStyle)

        viewModel.setVolumeControlStyle(VolumeControlStyle.BUTTONS)

        assertEquals(VolumeControlStyle.BUTTONS, viewModel.uiState.value.settings.volumeControlStyle)
        assertEquals(VolumeControlStyle.BUTTONS, repo.load().volumeControlStyle)
    }

    @Test
    fun `setVolumeSliderLevel debounces rapid updates and dispatches clamped SetVolume`() = runTest(testDispatcher) {
        val sentCommands = mutableListOf<CommandRequest>()
        val transport = FakeDeckTransport(
            onExecuteCommand = { request ->
                sentCommands.add(request)
                CommandResult(commandId = "cmd-vol", action = request.action, success = true, message = "OK")
            }
        )
        val viewModel = DeckViewModel(FakeSettingsRepository(AgentSettings()), transport)

        viewModel.setVolumeSliderLevel(25)
        viewModel.setVolumeSliderLevel(48)
        viewModel.setVolumeSliderLevel(110)

        // Debounce has not elapsed yet; optimistic UI reflects clamped level.
        assertEquals(100, viewModel.uiState.value.effectiveVolumePercent)
        assertTrue(sentCommands.isEmpty())

        advanceUntilIdle()

        assertEquals(1, sentCommands.size)
        assertEquals(CommandActions.SET_VOLUME, sentCommands.single().action)
        assertEquals("100", sentCommands.single().parameters?.get("level"))
    }

    @Test
    fun `toggleMute dispatches VolumeMute command`() = runTest(testDispatcher) {
        val sentCommands = mutableListOf<CommandRequest>()
        val transport = FakeDeckTransport(
            onExecuteCommand = { request ->
                sentCommands.add(request)
                CommandResult(commandId = "cmd-mute", action = request.action, success = true, message = "Muted")
            }
        )
        val viewModel = DeckViewModel(FakeSettingsRepository(AgentSettings()), transport)

        viewModel.toggleMute()
        advanceUntilIdle()

        assertEquals(1, sentCommands.size)
        assertEquals(CommandActions.VOLUME_MUTE, sentCommands.single().action)
    }
}

private class FakeSettingsRepository(
    private var current: AgentSettings
) : SettingsRepository {
    override fun load(): AgentSettings = current
    override fun save(settings: AgentSettings) {
        current = settings
    }
}

private class FakeDeckTransport(
    private val onConnect: suspend FakeDeckTransport.(AgentSettings) -> Unit = {},
    private val onDisconnect: suspend FakeDeckTransport.() -> Unit = {},
    private val onSetMode: suspend FakeDeckTransport.(String) -> DeckState = { modeId ->
        DeckState(activeModeId = modeId)
    },
    private val onExecuteCommand: suspend FakeDeckTransport.(CommandRequest) -> CommandResult = { request ->
        CommandResult(commandId = "cmd-ok", action = request.action, success = true, message = "OK")
    },
    private val onGetConfiguration: suspend FakeDeckTransport.() -> DeckConfiguration = {
        DeckConfiguration()
    },
    private val onUpdateConfiguration: suspend FakeDeckTransport.(DeckConfiguration) -> DeckConfiguration = { config ->
        config
    }
) : DeckTransport {
    private val _connectionStatus = MutableStateFlow<ConnectionStatus>(ConnectionStatus.Disconnected)
    override val connectionStatus: StateFlow<ConnectionStatus> = _connectionStatus.asStateFlow()

    private val _deckState = MutableStateFlow<DeckState?>(null)
    override val deckState: StateFlow<DeckState?> = _deckState.asStateFlow()

    var lastConnectedSettings: AgentSettings? = null
        private set

    fun emitStatus(status: ConnectionStatus) {
        _connectionStatus.value = status
    }

    fun emitDeckState(state: DeckState?) {
        _deckState.value = state
    }

    override suspend fun connect(settings: AgentSettings) {
        lastConnectedSettings = settings
        onConnect(settings)
    }

    override suspend fun disconnect() {
        onDisconnect()
    }

    override suspend fun setMode(modeId: String): DeckState = onSetMode(modeId)

    override suspend fun executeCommand(request: CommandRequest): CommandResult = onExecuteCommand(request)

    override suspend fun getConfiguration(): DeckConfiguration = onGetConfiguration()

    override suspend fun updateConfiguration(configuration: DeckConfiguration): DeckConfiguration =
        onUpdateConfiguration(configuration)
}
