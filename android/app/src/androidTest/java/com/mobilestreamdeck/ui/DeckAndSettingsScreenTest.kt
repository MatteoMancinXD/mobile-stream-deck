package com.mobilestreamdeck.ui

import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import com.mobilestreamdeck.settings.AgentSettings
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
    fun deckScreen_highlightsActiveMode_showsTransitionProgress_andDispatchesModeAndQuickActions() {
        var selectedMode: String? = null
        var clickedButton: DeckButton? = null

        val uiState = DeckUiState(
            settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"),
            connectionStatus = ConnectionStatus.Connected,
            transitioningModeId = "gaming",
            commandFeedback = CommandFeedback(
                title = "System Stats",
                message = "System stats for DESKTOP-PC",
                details = "Host: DESKTOP-PC • Agent RAM: 45.0 MB"
            ),
            deckState = DeckState(
                activeModeId = "dev",
                availableModes = listOf(
                    DeckModeSummary("idle", "Idle", "home", isActive = false),
                    DeckModeSummary("gaming", "Gaming", "sports_esports", isActive = false),
                    DeckModeSummary("dev", "DEV", "code", isActive = true),
                    DeckModeSummary("studio", "Studio", "school", isActive = false)
                ),
                buttons = listOf(
                    DeckButton("sys-clean", "Clean", "cleaning_services", CommandRequest("Clean"), order = 1),
                    DeckButton("vol-up", "Volume +", "volume_up", CommandRequest("VolumeUp"), order = 2),
                    DeckButton("sys-stats", "System Stats", "monitoring", CommandRequest("GetSystemStats"), order = 3)
                )
            )
        )

        composeRule.setContent {
            MobileStreamDeckTheme {
                DeckScreen(
                    uiState = uiState,
                    onConnectClick = {},
                    onDisconnectClick = {},
                    onOpenSettingsClick = {},
                    onSelectMode = { selectedMode = it },
                    onQuickActionClick = { clickedButton = it },
                    onDismissFeedback = {}
                )
            }
        }

        composeRule.onNodeWithTag("mode-chip-dev").assertIsSelected()
        composeRule.onNodeWithTag("mode-progress-gaming").assertIsDisplayed()
        composeRule.onNodeWithText("Host: DESKTOP-PC • Agent RAM: 45.0 MB").assertIsDisplayed()

        composeRule.onNodeWithTag("mode-chip-studio").performClick()
        assertEquals("studio", selectedMode)

        composeRule.onNodeWithText("Clean").performClick()
        assertEquals("sys-clean", clickedButton?.id)
    }

    @Test
    fun settingsScreen_listsLauncherPresets_andSavesSelection() {
        var selectedPreset: String? = null
        var saved = false

        val uiState = DeckUiState(
            settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "tok"),
            connectionStatus = ConnectionStatus.Connected,
            selectedLauncherId = "ubisoft",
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
                    onSaveLauncherPresetClick = { saved = true }
                )
            }
        }

        composeRule.onNodeWithTag("launcher-preset-ubisoft").assertIsSelected()
        composeRule.onNodeWithText("Steam").assertIsDisplayed().performClick()
        assertEquals("steam", selectedPreset)

        composeRule.onNodeWithText("Save Launcher Preset").performClick()
        assertEquals(true, saved)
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
