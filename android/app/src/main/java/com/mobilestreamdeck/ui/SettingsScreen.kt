package com.mobilestreamdeck.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.Visibility
import androidx.compose.material.icons.filled.VisibilityOff
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import com.mobilestreamdeck.settings.AgentSettings
import com.mobilestreamdeck.settings.VolumeControlStyle
import com.mobilestreamdeck.transport.ConnectionStatus
import com.mobilestreamdeck.transport.DeckConfiguration
import com.mobilestreamdeck.transport.LauncherPreset
import com.mobilestreamdeck.ui.theme.MobileStreamDeckTheme

@Composable
fun SettingsScreen(
    uiState: DeckUiState,
    onHostChange: (String) -> Unit,
    onPortChange: (String) -> Unit,
    onPairingTokenChange: (String) -> Unit,
    onEmulatorPresetClick: () -> Unit,
    onSaveAndConnectClick: () -> Unit,
    onSelectVolumeControlStyle: (VolumeControlStyle) -> Unit = {},
    onSelectLauncherPreset: (String) -> Unit = {},
    onSaveLauncherPresetClick: () -> Unit = {},
    onBackClick: () -> Unit = {},
    modifier: Modifier = Modifier
) {
    var showToken by remember { mutableStateOf(false) }

    Column(
        modifier = modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            IconButton(
                onClick = onBackClick,
                modifier = Modifier.testTag("settings-back-button")
            ) {
                Icon(
                    imageVector = Icons.AutoMirrored.Filled.ArrowBack,
                    contentDescription = "Back to Deck"
                )
            }
            Text(
                text = "Settings",
                style = MaterialTheme.typography.headlineSmall,
                fontWeight = FontWeight.Bold
            )
        }

        Text(
            text = "PC Agent Connection",
            style = MaterialTheme.typography.titleMedium,
            fontWeight = FontWeight.Bold
        )
        Text(
            text = "Enter your Windows PC's LAN IP or use the Android Emulator preset (10.0.2.2:5284).",
            style = MaterialTheme.typography.bodyMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )

        OutlinedButton(
            onClick = onEmulatorPresetClick,
            modifier = Modifier.fillMaxWidth()
        ) {
            Text("Use Emulator Preset (10.0.2.2:5284)")
        }

        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            OutlinedTextField(
                value = uiState.settings.host,
                onValueChange = onHostChange,
                label = { Text("Host / IP") },
                singleLine = true,
                modifier = Modifier.weight(2f)
            )
            OutlinedTextField(
                value = uiState.portInput,
                onValueChange = onPortChange,
                label = { Text("Port") },
                singleLine = true,
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                modifier = Modifier.weight(1f)
            )
        }

        OutlinedTextField(
            value = uiState.settings.pairingToken,
            onValueChange = onPairingTokenChange,
            label = { Text("Pairing Token") },
            singleLine = true,
            visualTransformation = if (showToken) VisualTransformation.None else PasswordVisualTransformation(),
            trailingIcon = {
                IconButton(onClick = { showToken = !showToken }) {
                    Icon(
                        imageVector = if (showToken) Icons.Default.VisibilityOff else Icons.Default.Visibility,
                        contentDescription = if (showToken) "Hide token" else "Show token"
                    )
                }
            },
            modifier = Modifier.fillMaxWidth()
        )

        Button(
            onClick = onSaveAndConnectClick,
            modifier = Modifier.fillMaxWidth()
        ) {
            Text("Save & Connect")
        }

        HorizontalDivider()

        Text(
            text = "Volume Control Style",
            style = MaterialTheme.typography.titleLarge,
            fontWeight = FontWeight.Bold
        )
        Text(
            text = "Choose between the vertical volume slider on the Deck or classic Volume - / Volume + grid buttons.",
            style = MaterialTheme.typography.bodyMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )

        Column(
            modifier = Modifier
                .fillMaxWidth()
                .selectableGroup(),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            VolumeControlStyle.entries.forEach { style ->
                val isSelected = uiState.settings.volumeControlStyle == style
                val subtitle = when (style) {
                    VolumeControlStyle.VERTICAL_SLIDER -> "Show vertical slider alongside the grid and hide Volume -/+ tiles"
                    VolumeControlStyle.BUTTONS -> "Hide vertical slider and show Volume -/+ tiles in the grid"
                }
                Card(
                    colors = CardDefaults.cardColors(
                        containerColor = if (isSelected) {
                            MaterialTheme.colorScheme.primaryContainer
                        } else {
                            MaterialTheme.colorScheme.surfaceVariant
                        }
                    ),
                    modifier = Modifier
                        .fillMaxWidth()
                        .selectable(
                            selected = isSelected,
                            onClick = { onSelectVolumeControlStyle(style) },
                            role = Role.RadioButton
                        )
                        .testTag("volume-style-${style.storageValue}")
                ) {
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(horizontal = 12.dp, vertical = 10.dp),
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(10.dp)
                    ) {
                        RadioButton(
                            selected = isSelected,
                            onClick = null
                        )
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = style.label,
                                style = MaterialTheme.typography.titleSmall,
                                fontWeight = FontWeight.SemiBold
                            )
                            Text(
                                text = subtitle,
                                style = MaterialTheme.typography.bodySmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant
                            )
                        }
                    }
                }
            }
        }

        HorizontalDivider()

        Text(
            text = "Gaming Launcher Preset",
            style = MaterialTheme.typography.titleLarge,
            fontWeight = FontWeight.Bold
        )
        Text(
            text = "Select the launcher opened when Gaming Mode activates. Changes apply on the next Gaming activation.",
            style = MaterialTheme.typography.bodyMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )

        if (uiState.launcherPresets.isEmpty()) {
            Text(
                text = "Connect to PC Agent to load available Launcher Presets.",
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        } else {
            val activeLauncherId = uiState.selectedLauncherId.ifBlank {
                uiState.deckConfiguration?.selectedGamingLauncherId.orEmpty()
            }
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .selectableGroup(),
                verticalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                uiState.launcherPresets.forEach { preset ->
                    val isSelected = preset.id.equals(activeLauncherId, ignoreCase = true)
                    Card(
                        colors = CardDefaults.cardColors(
                            containerColor = if (isSelected) {
                                MaterialTheme.colorScheme.primaryContainer
                            } else {
                                MaterialTheme.colorScheme.surfaceVariant
                            }
                        ),
                        modifier = Modifier
                            .fillMaxWidth()
                            .selectable(
                                selected = isSelected,
                                onClick = { onSelectLauncherPreset(preset.id) },
                                role = Role.RadioButton
                            )
                            .testTag("launcher-preset-${preset.id.lowercase()}")
                    ) {
                        Row(
                            modifier = Modifier
                                .fillMaxWidth()
                                .padding(horizontal = 12.dp, vertical = 10.dp),
                            verticalAlignment = Alignment.CenterVertically,
                            horizontalArrangement = Arrangement.spacedBy(10.dp)
                        ) {
                            RadioButton(
                                selected = isSelected,
                                onClick = null
                            )
                            Column(modifier = Modifier.weight(1f)) {
                                Text(
                                    text = preset.name,
                                    style = MaterialTheme.typography.titleSmall,
                                    fontWeight = FontWeight.SemiBold
                                )
                                Text(
                                    text = preset.target,
                                    style = MaterialTheme.typography.bodySmall,
                                    color = MaterialTheme.colorScheme.onSurfaceVariant
                                )
                            }
                        }
                    }
                }
            }

            Button(
                onClick = onSaveLauncherPresetClick,
                enabled = uiState.connectionStatus == ConnectionStatus.Connected && !uiState.isSavingConfiguration,
                modifier = Modifier.fillMaxWidth()
            ) {
                Text(if (uiState.isSavingConfiguration) "Saving..." else "Save Launcher Preset")
            }
        }

        uiState.commandFeedback?.let { feedback ->
            Text(
                text = feedback.message,
                style = MaterialTheme.typography.bodySmall,
                color = if (feedback.isError) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.primary
            )
        }

        HorizontalDivider()

        RecentActivitySection(items = uiState.recentActivity)
    }
}

@Composable
private fun RecentActivitySection(items: List<RecentActivityItem>) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .testTag("recent-activity-section"),
        verticalArrangement = Arrangement.spacedBy(6.dp)
    ) {
        Text(
            text = "Recent Activity",
            style = MaterialTheme.typography.titleLarge,
            fontWeight = FontWeight.Bold
        )
        if (items.isEmpty()) {
            Text(
                text = "No recent actions yet.",
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        } else {
            items.forEach { item ->
                Card(
                    colors = CardDefaults.cardColors(
                        containerColor = if (item.isError) {
                            MaterialTheme.colorScheme.errorContainer.copy(alpha = 0.45f)
                        } else {
                            MaterialTheme.colorScheme.surfaceVariant
                        }
                    ),
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(horizontal = 12.dp, vertical = 8.dp),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(
                            modifier = Modifier.weight(1f),
                            verticalArrangement = Arrangement.spacedBy(2.dp)
                        ) {
                            Text(
                                text = item.title,
                                style = MaterialTheme.typography.titleSmall,
                                fontWeight = FontWeight.SemiBold,
                                maxLines = 1,
                                overflow = TextOverflow.Ellipsis
                            )
                            if (!item.details.isNullOrBlank()) {
                                Text(
                                    text = item.details,
                                    style = MaterialTheme.typography.bodySmall,
                                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                                    maxLines = 2,
                                    overflow = TextOverflow.Ellipsis
                                )
                            }
                        }
                        Column(horizontalAlignment = Alignment.End) {
                            Text(
                                text = item.outcome,
                                style = MaterialTheme.typography.labelMedium,
                                fontWeight = FontWeight.Bold,
                                color = if (item.isError) {
                                    MaterialTheme.colorScheme.error
                                } else {
                                    MaterialTheme.colorScheme.primary
                                }
                            )
                            Text(
                                text = item.timestamp,
                                style = MaterialTheme.typography.labelSmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant
                            )
                        }
                    }
                }
            }
        }
    }
}

@Preview(widthDp = 840, heightDp = 390, showBackground = true)
@Composable
private fun SettingsScreenPreview() {
    MobileStreamDeckTheme {
        SettingsScreen(
            uiState = DeckUiState(
                settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "sample-token"),
                connectionStatus = ConnectionStatus.Connected,
                selectedLauncherId = "ubisoft",
                recentActivity = listOf(
                    RecentActivityItem(
                        timestamp = "10:15:02",
                        title = "System Stats",
                        outcome = "Success",
                        details = "Host: WORKSTATION-1 • Agent RAM: 42.5 MB"
                    ),
                    RecentActivityItem(
                        timestamp = "10:12:40",
                        title = "CHIUDI TUTTO",
                        outcome = "Success",
                        details = "Full Reset completed: all apps closed and Deck returned to Idle."
                    )
                ),
                deckConfiguration = DeckConfiguration(
                    selectedGamingLauncherId = "ubisoft",
                    launcherPresets = listOf(
                        LauncherPreset("ubisoft", "Ubisoft Connect", "uplay://"),
                        LauncherPreset("steam", "Steam", "steam://open/main"),
                        LauncherPreset("epic", "Epic Games", "com.epicgames.launcher://")
                    )
                )
            ),
            onHostChange = {},
            onPortChange = {},
            onPairingTokenChange = {},
            onEmulatorPresetClick = {},
            onSaveAndConnectClick = {},
            onSelectLauncherPreset = {},
            onSaveLauncherPresetClick = {},
            onBackClick = {}
        )
    }
}
