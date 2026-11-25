package com.mobilestreamdeck

import android.content.Context
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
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
        enableImmersiveFullscreen()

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

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) {
            enableImmersiveFullscreen()
        }
    }

    private fun enableImmersiveFullscreen() {
        WindowCompat.setDecorFitsSystemWindows(window, false)
        WindowCompat.getInsetsController(window, window.decorView).apply {
            systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
            hide(WindowInsetsCompat.Type.systemBars())
        }
    }
}

private enum class AppScreen {
    Deck,
    Settings
}

@Composable
private fun MobileStreamDeckApp(viewModel: DeckViewModel) {
    val uiState by viewModel.uiState.collectAsState()
    var currentScreen by remember {
        mutableStateOf(
            if (uiState.settings.pairingToken.isBlank()) AppScreen.Settings else AppScreen.Deck
        )
    }

    LaunchedEffect(Unit) {
        if (uiState.settings.pairingToken.isNotBlank()) {
            viewModel.connect()
        }
    }

    BackHandler(enabled = currentScreen == AppScreen.Settings) {
        currentScreen = AppScreen.Deck
    }

    Surface(modifier = Modifier.fillMaxSize()) {
        when (currentScreen) {
            AppScreen.Deck -> DeckScreen(
                uiState = uiState,
                onConnectClick = viewModel::connect,
                onDisconnectClick = viewModel::disconnect,
                onOpenSettingsClick = { currentScreen = AppScreen.Settings },
                onSelectMode = viewModel::selectMode,
                onQuickActionClick = viewModel::executeQuickAction,
                onVolumeSliderChange = viewModel::setVolumeSliderLevel,
                onVolumeMuteToggle = viewModel::toggleMute,
                onFullResetConfirm = viewModel::executeFullReset,
                onDismissFeedback = viewModel::dismissFeedback,
                onDismissSystemStats = viewModel::dismissSystemStats
            )
            AppScreen.Settings -> SettingsScreen(
                uiState = uiState,
                onHostChange = viewModel::updateHost,
                onPortChange = viewModel::updatePort,
                onPairingTokenChange = viewModel::updatePairingToken,
                onEmulatorPresetClick = viewModel::applyEmulatorPreset,
                onSaveAndConnectClick = {
                    viewModel.saveAndConnect()
                    currentScreen = AppScreen.Deck
                },
                onSelectVolumeControlStyle = viewModel::setVolumeControlStyle,
                onSelectLauncherPreset = viewModel::selectLauncherPreset,
                onSaveLauncherPresetClick = viewModel::saveLauncherPreset,
                onBackClick = { currentScreen = AppScreen.Deck }
            )
        }
    }
}
