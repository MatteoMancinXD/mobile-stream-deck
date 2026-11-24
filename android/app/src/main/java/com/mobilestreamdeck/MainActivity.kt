package com.mobilestreamdeck

import android.content.Context
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Apps
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewmodel.compose.viewModel
import com.mobilestreamdeck.settings.SharedPreferencesSettingsRepository
import com.mobilestreamdeck.transport.SignalRDeckTransport
import com.mobilestreamdeck.ui.DeckScreen
import com.mobilestreamdeck.ui.DeckViewModel
import com.mobilestreamdeck.ui.SettingsScreen
import com.mobilestreamdeck.ui.theme.MobileStreamDeckTheme

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        val prefs = getSharedPreferences("mobile_stream_deck_prefs", Context.MODE_PRIVATE)
        val settingsRepository = SharedPreferencesSettingsRepository(prefs)
        val deckTransport = SignalRDeckTransport()

        val factory = object : ViewModelProvider.Factory {
            @Suppress("UNCHECKED_CAST")
            override fun <T : ViewModel> create(modelClass: Class<T>): T {
                return DeckViewModel(settingsRepository, deckTransport) as T
            }
        }

        setContent {
            MobileStreamDeckTheme {
                val deckViewModel: DeckViewModel = viewModel(factory = factory)
                MobileStreamDeckApp(viewModel = deckViewModel)
            }
        }
    }
}

private enum class AppTab {
    Deck,
    Settings
}

@Composable
private fun MobileStreamDeckApp(viewModel: DeckViewModel) {
    val uiState by viewModel.uiState.collectAsState()
    var selectedTab by remember {
        mutableStateOf(
            if (uiState.settings.pairingToken.isBlank()) AppTab.Settings else AppTab.Deck
        )
    }

    LaunchedEffect(Unit) {
        if (uiState.settings.pairingToken.isNotBlank()) {
            viewModel.connect()
        }
    }

    Scaffold(
        bottomBar = {
            NavigationBar {
                NavigationBarItem(
                    selected = selectedTab == AppTab.Deck,
                    onClick = { selectedTab = AppTab.Deck },
                    icon = { Icon(Icons.Default.Apps, contentDescription = "Deck") },
                    label = { Text("Deck") }
                )
                NavigationBarItem(
                    selected = selectedTab == AppTab.Settings,
                    onClick = { selectedTab = AppTab.Settings },
                    icon = { Icon(Icons.Default.Settings, contentDescription = "Settings") },
                    label = { Text("Settings") }
                )
            }
        }
    ) { innerPadding ->
        when (selectedTab) {
            AppTab.Deck -> DeckScreen(
                uiState = uiState,
                onConnectClick = viewModel::connect,
                onDisconnectClick = viewModel::disconnect,
                onOpenSettingsClick = { selectedTab = AppTab.Settings },
                onSelectMode = viewModel::selectMode,
                onQuickActionClick = viewModel::executeQuickAction,
                onFullResetConfirm = viewModel::executeFullReset,
                onDismissFeedback = viewModel::dismissFeedback,
                modifier = Modifier.padding(innerPadding)
            )
            AppTab.Settings -> SettingsScreen(
                uiState = uiState,
                onHostChange = viewModel::updateHost,
                onPortChange = viewModel::updatePort,
                onPairingTokenChange = viewModel::updatePairingToken,
                onEmulatorPresetClick = viewModel::applyEmulatorPreset,
                onSaveAndConnectClick = {
                    viewModel.saveAndConnect()
                    selectedTab = AppTab.Deck
                },
                onSelectLauncherPreset = viewModel::selectLauncherPreset,
                onSaveLauncherPresetClick = viewModel::saveLauncherPreset,
                modifier = Modifier.padding(innerPadding)
            )
        }
    }
}
