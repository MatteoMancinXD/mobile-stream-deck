package com.mobilestreamdeck.ui

import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import com.mobilestreamdeck.settings.AgentSettings
import com.mobilestreamdeck.settings.VolumeControlStyle
import com.mobilestreamdeck.transport.CommandActions
import com.mobilestreamdeck.transport.CommandRequest
import com.mobilestreamdeck.transport.ConnectionStatus
import com.mobilestreamdeck.transport.DeckButton
import com.mobilestreamdeck.transport.DeckConfiguration
import com.mobilestreamdeck.transport.DeckModeSummary
import com.mobilestreamdeck.transport.DeckState
import com.mobilestreamdeck.transport.LauncherPreset
import com.mobilestreamdeck.ui.theme.MobileStreamDeckTheme
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test

class DeckAndSettingsScreenTest {

    @get:Rule
    val composeRule = createComposeRule()

    @Test
    fun deckScreen_renders5x3Grid_minimalHeader_leftColumnModes_andErrorOnlyFeedback() {
        var selectedMode: String? = null
        var clickedButton: DeckButton? = null
        var settingsOpened = false
        var reconnectCount = 0

        val fifteenButtons = listOf(
            DeckButton("vol-down", "Volume -", "volume_down", CommandRequest("VolumeDown"), order = 1),
            DeckButton("vol-up", "Volume +", "volume_up", CommandRequest("VolumeUp"), order = 2),
            DeckButton("vol-mute", "Mute", "volume_off", CommandRequest("VolumeMute"), order = 3),
            DeckButton("media-prev", "Prev", "skip_previous", CommandRequest("MediaPrevious"), order = 4),
            DeckButton("media-play", "Play/Pause", "play_pause", CommandRequest("MediaPlayPause"), order = 5),
            DeckButton("media-next", "Next", "skip_next", CommandRequest("MediaNext"), order = 6),
            DeckButton("game-discord", "Discord", "chat", CommandRequest("LaunchApp"), order = 30),
            DeckButton("game-spotify", "Spotify", "music_note", CommandRequest("LaunchApp"), order = 31),
            DeckButton("game-overlay", "Game Bar", "videogame_asset", CommandRequest("KeyCombo"), order = 32),
            DeckButton("sys-clean", "Clean", "cleaning_services", CommandRequest("Clean"), order = 80),
            DeckButton("sys-stats", "System Stats", "monitoring", CommandRequest("GetSystemStats"), order = 90),
            DeckButton("sys-lock", "Lock PC", "lock", CommandRequest(CommandActions.LOCK_SCREEN), order = 99),
            DeckButton("sys-sleep", "Sleep", "bedtime", CommandRequest(CommandActions.SLEEP_PC), order = 100),
            DeckButton("sys-restart", "Restart", "restart_alt", CommandRequest(CommandActions.RESTART_PC), order = 101),
            DeckButton("sys-shutdown", "Shutdown", "power_settings_new", CommandRequest(CommandActions.SHUTDOWN_PC), order = 102)
        )

        val uiState = DeckUiState(
            settings = AgentSettings(
                host = "10.0.2.2",
                port = 5284,
                pairingToken = "tok",
                volumeControlStyle = VolumeControlStyle.BUTTONS
            ),
            connectionStatus = ConnectionStatus.Disconnected,
            transitioningModeId = "dev",
            commandFeedback = CommandFeedback(
                title = "Clean",
                message = "Failed to run Clean",
                isError = true
            ),
            deckState = DeckState(
                activeModeId = "gaming",
                availableModes = listOf(
                    DeckModeSummary("idle", "Idle", "home", isActive = false),
                    DeckModeSummary("gaming", "Gaming", "sports_esports", isActive = true),
                    DeckModeSummary("dev", "DEV", "code", isActive = false),
                    DeckModeSummary("studio", "Studio", "school", isActive = false)
                ),
                buttons = fifteenButtons
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = uiState,
                    onConnectClick = { reconnectCount++ },
                    onDisconnectClick = {},
                    onOpenSettingsClick = { settingsOpened = true },
                    onSelectMode = { selectedMode = it },
                    onQuickActionClick = { clickedButton = it },
                    onDismissFeedback = {}
                )
            }
        }

        composeRule.onNodeWithTag("connection-status-dot").assertIsDisplayed().performClick()
        assertEquals(1, reconnectCount)

        composeRule.onNodeWithTag("active-mode-indicator").assertIsDisplayed()
        composeRule.onNodeWithTag("open-settings-button").assertIsDisplayed().performClick()
        assertEquals(true, settingsOpened)

        composeRule.onNodeWithTag("mode-chip-gaming").assertIsSelected()
        composeRule.onNodeWithTag("mode-progress-dev").assertIsDisplayed()
        composeRule.onNodeWithTag("deck-error-notice").assertIsDisplayed()
        composeRule.onNodeWithTag("deck-grid").assertIsDisplayed()

        fifteenButtons.forEach { button ->
            composeRule.onNodeWithTag("deck-tile-${button.id}").assertIsDisplayed()
        }

        composeRule.onNodeWithTag("mode-chip-studio").performClick()
        assertEquals("studio", selectedMode)

        composeRule.onNodeWithTag("deck-tile-sys-clean").performClick()
        assertEquals("sys-clean", clickedButton?.id)
    }

    @Test
    fun deckScreen_powerActions_lockAndSleepImmediate_restartAndShutdownRequire1StepConfirmation() {
        val dispatched = mutableListOf<DeckButton>()

        val powerButtons = listOf(
            DeckButton("sys-lock", "Lock PC", "lock", CommandRequest(CommandActions.LOCK_SCREEN), order = 99),
            DeckButton("sys-sleep", "Sleep", "bedtime", CommandRequest(CommandActions.SLEEP_PC), order = 100),
            DeckButton("sys-restart", "Restart", "restart_alt", CommandRequest(CommandActions.RESTART_PC), order = 101),
            DeckButton("sys-shutdown", "Shutdown", "power_settings_new", CommandRequest(CommandActions.SHUTDOWN_PC), order = 102)
        )

        val uiState = DeckUiState(
            settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"),
            connectionStatus = ConnectionStatus.Connected,
            deckState = DeckState(
                activeModeId = "idle",
                availableModes = listOf(DeckModeSummary("idle", "Idle", "home", isActive = true)),
                buttons = powerButtons
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = uiState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {},
                    onQuickActionClick = { dispatched += it }
                )
            }
        }

        composeRule.onNodeWithTag("deck-tile-sys-lock").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertDoesNotExist()
        assertEquals(listOf("sys-lock"), dispatched.map { it.id })

        composeRule.onNodeWithTag("deck-tile-sys-sleep").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertDoesNotExist()
        assertEquals(listOf("sys-lock", "sys-sleep"), dispatched.map { it.id })

        composeRule.onNodeWithTag("deck-tile-sys-restart").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertIsDisplayed()
        composeRule.onNodeWithTag("power-cancel-button").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertDoesNotExist()
        assertEquals(2, dispatched.size)

        composeRule.onNodeWithTag("deck-tile-sys-restart").performClick()
        composeRule.onNodeWithTag("power-confirm-button").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertDoesNotExist()
        assertEquals(listOf("sys-lock", "sys-sleep", "sys-restart"), dispatched.map { it.id })

        composeRule.onNodeWithTag("deck-tile-sys-shutdown").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertIsDisplayed()
        composeRule.onNodeWithTag("power-cancel-button").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertDoesNotExist()
        assertEquals(3, dispatched.size)

        composeRule.onNodeWithTag("deck-tile-sys-shutdown").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertIsDisplayed()
        composeRule.onNodeWithTag("power-confirm-button").performClick()
        composeRule.onNodeWithTag("power-confirm-dialog").assertDoesNotExist()
        assertEquals(listOf("sys-lock", "sys-sleep", "sys-restart", "sys-shutdown"), dispatched.map { it.id })
    }

    @Test
    fun settingsScreen_listsLauncherPresets_showsRecentActivity_andReturnsToDeck() {
        var selectedPreset: String? = null
        var saved = false
        var backedOut = false

        val recentItems = (1..10).map { idx ->
            RecentActivityItem(
                timestamp = "10:00:${idx.toString().padStart(2, '0')}",
                title = if (idx == 1) "System Stats" else "Action $idx",
                outcome = if (idx == 2) "Failed" else "Success",
                details = if (idx == 1) "Host: DESKTOP-PC" else "Detail $idx",
                isError = idx == 2
            )
        }

        val uiState = DeckUiState(
            settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"),
            connectionStatus = ConnectionStatus.Connected,
            selectedLauncherId = "ubisoft",
            recentActivity = recentItems,
            deckConfiguration = DeckConfiguration(
                pairingToken = "tok",
                selectedGamingLauncherId = "ubisoft",
                launcherPresets = listOf(
                    LauncherPreset("ubisoft", "Ubisoft Connect", "uplay://"),
                    LauncherPreset("steam", "Steam", "steam://open/main"),
                    LauncherPreset("epic", "Epic Games", "com.epicgames.launcher://")
                )
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                SettingsScreen(
                    uiState = uiState,
                    onHostChange = {},
                    onPortChange = {},
                    onPairingTokenChange = {},
                    onEmulatorPresetClick = {},
                    onSaveAndConnectClick = {},
                    onSelectLauncherPreset = { selectedPreset = it },
                    onSaveLauncherPresetClick = { saved = true },
                    onBackClick = { backedOut = true }
                )
            }
        }

        composeRule.onNodeWithTag("launcher-preset-ubisoft").assertIsSelected()
        composeRule.onNodeWithText("Steam").assertIsDisplayed().performClick()
        assertEquals("steam", selectedPreset)

        composeRule.onNodeWithText("Save Launcher Preset").performClick()
        assertEquals(true, saved)

        composeRule.onNodeWithTag("recent-activity-section").assertIsDisplayed()
        composeRule.onNodeWithText("System Stats").assertIsDisplayed()
        composeRule.onNodeWithText("Host: DESKTOP-PC").assertIsDisplayed()
        composeRule.onNodeWithText("Action 10").performScrollTo().assertIsDisplayed()

        composeRule.onNodeWithTag("settings-back-button").performClick()
        assertEquals(true, backedOut)
    }

    @Test
    fun deckScreen_chiudiTutto_cancelAtStep1_sendsZeroCommands() {
        var fullResetCount = 0
        setConnectedDeckContent(onFullResetConfirm = { fullResetCount++ })

        composeRule.onNodeWithTag("full-reset-button").assertIsDisplayed().performClick()
        composeRule.onNodeWithTag("full-reset-step1-dialog").assertIsDisplayed()
        composeRule.onNodeWithTag("full-reset-step1-cancel").performClick()

        composeRule.onNodeWithTag("full-reset-step1-dialog").assertDoesNotExist()
        composeRule.onNodeWithTag("full-reset-step2-dialog").assertDoesNotExist()
        assertEquals(0, fullResetCount)
    }

    @Test
    fun deckScreen_chiudiTutto_cancelAtStep2_sendsZeroCommands() {
        var fullResetCount = 0
        setConnectedDeckContent(onFullResetConfirm = { fullResetCount++ })

        composeRule.onNodeWithTag("full-reset-button").performClick()
        composeRule.onNodeWithTag("full-reset-step1-dialog").assertIsDisplayed()
        composeRule.onNodeWithTag("full-reset-step1-confirm").performClick()

        composeRule.onNodeWithTag("full-reset-step2-dialog").assertIsDisplayed()
        composeRule.onNodeWithTag("full-reset-step2-cancel").performClick()

        composeRule.onNodeWithTag("full-reset-step2-dialog").assertDoesNotExist()
        assertEquals(0, fullResetCount)
    }

    @Test
    fun deckScreen_chiudiTutto_dispatchesOnlyAfterBothConfirmations() {
        var fullResetCount = 0
        setConnectedDeckContent(onFullResetConfirm = { fullResetCount++ })

        composeRule.onNodeWithTag("full-reset-button").performClick()
        composeRule.onNodeWithTag("full-reset-step1-confirm").performClick()
        assertEquals(0, fullResetCount)

        composeRule.onNodeWithTag("full-reset-step2-dialog").assertIsDisplayed()
        composeRule.onNodeWithTag("full-reset-step2-confirm").performClick()

        composeRule.onNodeWithTag("full-reset-step2-dialog").assertDoesNotExist()
        assertEquals(1, fullResetCount)
    }

    @Test
    fun deckScreen_tappingSystemStatsTile_dispatchesAction() {
        var clicked: DeckButton? = null
        val statsState = connectedDeckState().copy(
            deckState = connectedDeckState().deckState?.copy(
                buttons = listOf(
                    DeckButton("sys-stats", "System Stats", "monitoring", CommandRequest(CommandActions.GET_SYSTEM_STATS), order = 90)
                )
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = statsState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {},
                    onQuickActionClick = { clicked = it }
                )
            }
        }

        composeRule.onNodeWithTag("deck-tile-sys-stats").performClick()
        assertEquals(CommandActions.GET_SYSTEM_STATS, clicked?.command?.action)
    }

    @Test
    fun deckScreen_systemStats_displaysModalWithMetrics_andDismissesCleanly() {
        var dismissedCount = 0
        val statsUiState = connectedDeckState().copy(
            systemStats = SystemStatsUi(
                host = "WORKSTATION-1",
                agentRam = "42.5 MB",
                cpus = "16",
                uptime = "2h 5m",
                activeAudioDevice = "Desktop Speakers"
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = statsUiState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {},
                    onDismissSystemStats = { dismissedCount++ }
                )
            }
        }

        composeRule.onNodeWithTag("system-stats-dialog").assertIsDisplayed()
        composeRule.onNodeWithText("WORKSTATION-1").assertIsDisplayed()
        composeRule.onNodeWithText("42.5 MB").assertIsDisplayed()
        composeRule.onNodeWithText("16").assertIsDisplayed()
        composeRule.onNodeWithText("2h 5m").assertIsDisplayed()
        composeRule.onNodeWithText("Desktop Speakers").assertIsDisplayed()

        composeRule.onNodeWithTag("system-stats-close-button").performClick()
        assertEquals(1, dismissedCount)
    }

    @Test
    fun deckScreen_systemStats_notShownWhenNull_evenWithErrorFeedback() {
        val errorState = connectedDeckState().copy(
            systemStats = null,
            commandFeedback = CommandFeedback(
                title = "System Stats",
                message = "Connection lost",
                isError = true
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = errorState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {},
                    onDismissSystemStats = {}
                )
            }
        }

        composeRule.onNodeWithTag("system-stats-dialog").assertDoesNotExist()
        composeRule.onNodeWithTag("deck-error-notice").assertIsDisplayed()
    }

    @Test
    fun deckScreen_verticalSliderMode_showsSliderAndHidesVolumeGridTiles() {
        var muteToggled = false
        val uiState = DeckUiState(
            settings = AgentSettings(
                host = "10.0.2.2",
                port = 5284,
                pairingToken = "tok",
                volumeControlStyle = VolumeControlStyle.VERTICAL_SLIDER
            ),
            connectionStatus = ConnectionStatus.Connected,
            deckState = DeckState(
                activeModeId = "idle",
                availableModes = listOf(DeckModeSummary("idle", "Idle", "home", isActive = true)),
                buttons = listOf(
                    DeckButton("vol-down", "Volume -", "volume_down", CommandRequest(CommandActions.VOLUME_DOWN), order = 1),
                    DeckButton("vol-up", "Volume +", "volume_up", CommandRequest(CommandActions.VOLUME_UP), order = 2),
                    DeckButton("vol-mute", "Mute", "volume_off", CommandRequest(CommandActions.VOLUME_MUTE), order = 3),
                    DeckButton("sys-clean", "Clean", "cleaning_services", CommandRequest("Clean"), order = 80)
                ),
                volumePercent = 64,
                isMuted = false
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = uiState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {},
                    onVolumeMuteToggle = { muteToggled = true }
                )
            }
        }

        composeRule.onNodeWithTag("volume-slider-panel").assertIsDisplayed()
        composeRule.onNodeWithTag("volume-slider-control").assertIsDisplayed()
        composeRule.onNodeWithTag("volume-percent-label").assertIsDisplayed()
        composeRule.onNodeWithText("64%").assertIsDisplayed()
        composeRule.onNodeWithTag("deck-tile-vol-down").assertDoesNotExist()
        composeRule.onNodeWithTag("deck-tile-vol-up").assertDoesNotExist()
        composeRule.onNodeWithTag("deck-tile-sys-clean").assertIsDisplayed()

        composeRule.onNodeWithTag("volume-mute-toggle").performClick()
        assertEquals(true, muteToggled)
    }

    @Test
    fun deckScreen_buttonsMode_hidesSliderAndRestoresVolumeGridTiles() {
        val uiState = DeckUiState(
            settings = AgentSettings(
                host = "10.0.2.2",
                port = 5284,
                pairingToken = "tok",
                volumeControlStyle = VolumeControlStyle.BUTTONS
            ),
            connectionStatus = ConnectionStatus.Connected,
            deckState = DeckState(
                activeModeId = "idle",
                availableModes = listOf(DeckModeSummary("idle", "Idle", "home", isActive = true)),
                buttons = listOf(
                    DeckButton("vol-down", "Volume -", "volume_down", CommandRequest(CommandActions.VOLUME_DOWN), order = 1),
                    DeckButton("vol-up", "Volume +", "volume_up", CommandRequest(CommandActions.VOLUME_UP), order = 2),
                    DeckButton("vol-mute", "Mute", "volume_off", CommandRequest(CommandActions.VOLUME_MUTE), order = 3)
                ),
                volumePercent = 40
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = uiState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {}
                )
            }
        }

        composeRule.onNodeWithTag("volume-slider-panel").assertDoesNotExist()
        composeRule.onNodeWithTag("deck-tile-vol-down").assertIsDisplayed()
        composeRule.onNodeWithTag("deck-tile-vol-up").assertIsDisplayed()
    }

    @Test
    fun settingsScreen_volumeControlStyle_selectsBetweenVerticalSliderAndButtons() {
        var selectedStyle: VolumeControlStyle? = null

        composeRule.setContent {
            MobileStreamDeckTheme {
                SettingsScreen(
                    uiState = DeckUiState(
                        settings = AgentSettings(volumeControlStyle = VolumeControlStyle.VERTICAL_SLIDER)
                    ),
                    onHostChange = {},
                    onPortChange = {},
                    onPairingTokenChange = {},
                    onEmulatorPresetClick = {},
                    onSaveAndConnectClick = {},
                    onSelectVolumeControlStyle = { selectedStyle = it }
                )
            }
        }

        composeRule.onNodeWithTag("volume-style-vertical_slider")
            .performScrollTo()
            .assertIsSelected()
        composeRule.onNodeWithTag("volume-style-buttons")
            .performScrollTo()
            .performClick()

        assertEquals(VolumeControlStyle.BUTTONS, selectedStyle)
    }

    @Test
    fun deckScreen_collapsibleSidebar_collapsesExpandsGridAndKeepsControlsAccessible() {
        var settingsOpened = false
        val buttons16 = (1..16).map { idx ->
            DeckButton(
                id = "btn-$idx",
                label = "Action $idx",
                icon = "bolt",
                command = CommandRequest("Clean"),
                order = idx
            )
        }
        val uiState = DeckUiState(
            settings = AgentSettings(
                host = "10.0.2.2",
                port = 5284,
                pairingToken = "tok",
                volumeControlStyle = VolumeControlStyle.BUTTONS
            ),
            connectionStatus = ConnectionStatus.Connected,
            deckState = DeckState(
                activeModeId = "dev",
                availableModes = listOf(
                    DeckModeSummary("idle", "Idle", "home", isActive = false),
                    DeckModeSummary("dev", "DEV", "code", isActive = true)
                ),
                buttons = buttons16
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = uiState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = { settingsOpened = true }
                )
            }
        }

        // Expanded sidebar: 5x3 = 15 tiles, 16th button not yet shown
        composeRule.onNodeWithTag("mode-chip-dev").assertIsDisplayed()
        composeRule.onNodeWithTag("deck-tile-btn-16").assertDoesNotExist()

        // Collapse sidebar -> 6x3 = 18 tiles, 16th button becomes visible, Settings & dot stay accessible
        composeRule.onNodeWithTag("toggle-sidebar-button").performClick()
        composeRule.onNodeWithTag("collapsed-sidebar-rail").assertIsDisplayed()
        composeRule.onNodeWithTag("mode-chip-dev").assertDoesNotExist()
        composeRule.onNodeWithTag("connection-status-dot").assertIsDisplayed()
        composeRule.onNodeWithTag("full-reset-button").assertIsDisplayed()
        composeRule.onNodeWithTag("deck-tile-btn-16").assertIsDisplayed()

        composeRule.onNodeWithTag("open-settings-button").performClick()
        assertEquals(true, settingsOpened)

        // Expand sidebar again
        composeRule.onNodeWithTag("toggle-sidebar-button").performClick()
        composeRule.onNodeWithTag("collapsed-sidebar-rail").assertDoesNotExist()
        composeRule.onNodeWithTag("mode-chip-dev").assertIsDisplayed()
    }

    private fun setConnectedDeckContent(onFullResetConfirm: () -> Unit) {
        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = connectedDeckState(),
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {},
                    onFullResetConfirm = onFullResetConfirm
                )
            }
        }
    }

    private fun connectedDeckState(): DeckUiState = DeckUiState(
        settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"),
        connectionStatus = ConnectionStatus.Connected,
        deckState = DeckState(
            activeModeId = "dev",
            availableModes = listOf(
                DeckModeSummary("idle", "Idle", "home", isActive = false),
                DeckModeSummary("dev", "DEV", "code", isActive = true)
            ),
            buttons = listOf(
                DeckButton("vol-up", "Volume +", "volume_up", CommandRequest("VolumeUp"), order = 1)
            )
        )
    )
}
