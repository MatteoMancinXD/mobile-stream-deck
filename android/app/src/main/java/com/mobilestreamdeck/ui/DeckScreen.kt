package com.mobilestreamdeck.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilterChip
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import com.mobilestreamdeck.settings.AgentSettings
import com.mobilestreamdeck.transport.AudioDeviceInfo
import com.mobilestreamdeck.transport.CommandActions
import com.mobilestreamdeck.transport.CommandRequest
import com.mobilestreamdeck.transport.ConnectionStatus
import com.mobilestreamdeck.transport.DeckButton
import com.mobilestreamdeck.transport.DeckModeSummary
import com.mobilestreamdeck.transport.DeckState
import com.mobilestreamdeck.ui.theme.MobileStreamDeckTheme

private enum class FullResetConfirmationStep {
    None,
    Step1,
    Step2
}

@Composable
fun DeckScreen(
    uiState: DeckUiState,
    onConnectClick: () -> Unit,
    onDisconnectClick: () -> Unit,
    onOpenSettingsClick: () -> Unit,
    onSelectMode: (String) -> Unit = {},
    onQuickActionClick: (DeckButton) -> Unit = {},
    onFullResetConfirm: () -> Unit = {},
    onDismissFeedback: () -> Unit = {},
    modifier: Modifier = Modifier
) {
    var confirmationStep by remember { mutableStateOf(FullResetConfirmationStep.None) }

    Column(
        modifier = modifier
            .fillMaxSize()
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        ConnectionStatusCard(
            status = uiState.connectionStatus,
            hostSummary = "${uiState.settings.host}:${uiState.settings.port}",
            onConnectClick = onConnectClick,
            onDisconnectClick = onDisconnectClick,
            onOpenSettingsClick = onOpenSettingsClick
        )

        val state = uiState.deckState
        if (state == null) {
            EmptyDeckPlaceholder(
                status = uiState.connectionStatus,
                onOpenSettingsClick = onOpenSettingsClick,
                onConnectClick = onConnectClick,
                modifier = Modifier.weight(1f)
            )
        } else {
            ActiveModeBanner(
                activeMode = uiState.activeMode,
                activeModeId = state.activeModeId,
                audioDevice = state.activeAudioDevice,
                transitioningModeId = uiState.transitioningModeId
            )

            AvailableModesRow(
                modes = state.availableModes,
                transitioningModeId = uiState.transitioningModeId,
                onSelectMode = onSelectMode
            )

            uiState.commandFeedback?.let { feedback ->
                CommandFeedbackBanner(
                    feedback = feedback,
                    onDismiss = onDismissFeedback
                )
            }

            val quickActions = state.buttons
                .filterNot { it.command.action.equals(CommandActions.FULL_RESET, ignoreCase = true) }
                .sortedBy { it.order }

            Text(
                text = "Quick Actions (${quickActions.size})",
                style = MaterialTheme.typography.titleMedium,
                fontWeight = FontWeight.SemiBold
            )

            LazyVerticalGrid(
                columns = GridCells.Adaptive(minSize = 140.dp),
                contentPadding = PaddingValues(bottom = 8.dp),
                horizontalArrangement = Arrangement.spacedBy(10.dp),
                verticalArrangement = Arrangement.spacedBy(10.dp),
                modifier = Modifier.weight(1f)
            ) {
                items(
                    items = quickActions,
                    key = { it.id }
                ) { button ->
                    DeckButtonTile(
                        button = button,
                        onClick = { onQuickActionClick(button) }
                    )
                }
            }

            FullResetSection(
                onClick = { confirmationStep = FullResetConfirmationStep.Step1 }
            )
        }
    }

    FullResetConfirmationDialogs(
        step = confirmationStep,
        onAdvanceToStep2 = { confirmationStep = FullResetConfirmationStep.Step2 },
        onDismiss = { confirmationStep = FullResetConfirmationStep.None },
        onConfirmFinal = {
            confirmationStep = FullResetConfirmationStep.None
            onFullResetConfirm()
        }
    )
}

private data class ConnectionStatusUi(
    val badgeLabel: String,
    val badgeColor: Color,
    val errorDetail: String? = null,
    val emptyMessage: String
)

private fun ConnectionStatus.toUi(): ConnectionStatusUi = when (this) {
    ConnectionStatus.Connected -> ConnectionStatusUi(
        badgeLabel = "Connected",
        badgeColor = Color(0xFF22C55E),
        emptyMessage = "Connected. Waiting for DeckState..."
    )
    ConnectionStatus.Connecting -> ConnectionStatusUi(
        badgeLabel = "Connecting",
        badgeColor = Color(0xFFF59E0B),
        emptyMessage = "Connecting to PC Agent..."
    )
    ConnectionStatus.Disconnected -> ConnectionStatusUi(
        badgeLabel = "Disconnected",
        badgeColor = Color(0xFF94A3B8),
        emptyMessage = "Not connected to PC Agent yet."
    )
    is ConnectionStatus.AuthError -> ConnectionStatusUi(
        badgeLabel = "Auth Error",
        badgeColor = Color(0xFFEF4444),
        errorDetail = message,
        emptyMessage = "Check your Pairing Token in Settings."
    )
    is ConnectionStatus.Error -> ConnectionStatusUi(
        badgeLabel = "Error",
        badgeColor = Color(0xFFEF4444),
        errorDetail = message,
        emptyMessage = "Could not reach PC Agent. Verify host, port, and that the agent is running."
    )
}

@Composable
private fun ConnectionStatusCard(
    status: ConnectionStatus,
    hostSummary: String,
    onConnectClick: () -> Unit,
    onDisconnectClick: () -> Unit,
    onOpenSettingsClick: () -> Unit
) {
    val statusUi = status.toUi()

    Card(
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
        modifier = Modifier.fillMaxWidth()
    ) {
        Column(
            modifier = Modifier.padding(14.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Column(modifier = Modifier.weight(1f)) {
                    Text(
                        text = "PC Agent",
                        style = MaterialTheme.typography.labelMedium,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Text(
                        text = hostSummary,
                        style = MaterialTheme.typography.bodyMedium,
                        fontWeight = FontWeight.Medium
                    )
                }
                Surface(
                    color = statusUi.badgeColor.copy(alpha = 0.18f),
                    shape = MaterialTheme.shapes.small
                ) {
                    Text(
                        text = statusUi.badgeLabel,
                        color = statusUi.badgeColor,
                        style = MaterialTheme.typography.labelLarge,
                        fontWeight = FontWeight.Bold,
                        modifier = Modifier.padding(horizontal = 10.dp, vertical = 4.dp)
                    )
                }
            }

            if (statusUi.errorDetail != null) {
                Text(
                    text = statusUi.errorDetail,
                    color = MaterialTheme.colorScheme.error,
                    style = MaterialTheme.typography.bodySmall
                )
            }

            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                if (status == ConnectionStatus.Connected || status == ConnectionStatus.Connecting) {
                    OutlinedButton(onClick = onDisconnectClick) {
                        Text("Disconnect")
                    }
                } else {
                    Button(onClick = onConnectClick) {
                        Text("Connect")
                    }
                }
                OutlinedButton(onClick = onOpenSettingsClick) {
                    Text("Settings")
                }
            }
        }
    }
}

@Composable
private fun ActiveModeBanner(
    activeMode: DeckModeSummary?,
    activeModeId: String,
    audioDevice: AudioDeviceInfo?,
    transitioningModeId: String?
) {
    Card(
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.primaryContainer),
        modifier = Modifier.fillMaxWidth()
    ) {
        Column(
            modifier = Modifier.padding(14.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp)
        ) {
            Text(
                text = if (transitioningModeId != null) "Transitioning Mode..." else "Active Mode",
                style = MaterialTheme.typography.labelMedium,
                color = MaterialTheme.colorScheme.onPrimaryContainer.copy(alpha = 0.8f)
            )
            Text(
                text = activeMode?.name ?: activeModeId,
                style = MaterialTheme.typography.headlineSmall,
                fontWeight = FontWeight.Bold,
                color = MaterialTheme.colorScheme.onPrimaryContainer
            )
            if (!activeMode?.description.isNullOrBlank()) {
                Text(
                    text = activeMode!!.description!!,
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onPrimaryContainer.copy(alpha = 0.85f)
                )
            }
            if (audioDevice != null) {
                Text(
                    text = "Audio: ${audioDevice.name}",
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onPrimaryContainer.copy(alpha = 0.8f)
                )
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun AvailableModesRow(
    modes: List<DeckModeSummary>,
    transitioningModeId: String?,
    onSelectMode: (String) -> Unit
) {
    if (modes.isEmpty()) return

    FlowRow(
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalArrangement = Arrangement.spacedBy(6.dp)
    ) {
        modes.forEach { mode ->
            val isTransitioning = transitioningModeId?.equals(mode.id, ignoreCase = true) == true
            FilterChip(
                selected = mode.isActive,
                enabled = transitioningModeId == null,
                onClick = { onSelectMode(mode.id) },
                leadingIcon = if (isTransitioning) {
                    {
                        CircularProgressIndicator(
                            modifier = Modifier
                                .size(16.dp)
                                .testTag("mode-progress-${mode.id.lowercase()}"),
                            strokeWidth = 2.dp
                        )
                    }
                } else {
                    null
                },
                label = { Text(mode.name) },
                modifier = Modifier.testTag("mode-chip-${mode.id.lowercase()}")
            )
        }
    }
}

@Composable
private fun CommandFeedbackBanner(
    feedback: CommandFeedback,
    onDismiss: () -> Unit
) {
    val containerColor = if (feedback.isError) {
        MaterialTheme.colorScheme.errorContainer
    } else {
        MaterialTheme.colorScheme.secondaryContainer
    }
    val contentColor = if (feedback.isError) {
        MaterialTheme.colorScheme.onErrorContainer
    } else {
        MaterialTheme.colorScheme.onSecondaryContainer
    }

    Card(
        colors = CardDefaults.cardColors(containerColor = containerColor),
        modifier = Modifier.fillMaxWidth()
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 14.dp, vertical = 10.dp),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(
                modifier = Modifier.weight(1f),
                verticalArrangement = Arrangement.spacedBy(2.dp)
            ) {
                Text(
                    text = feedback.title,
                    style = MaterialTheme.typography.labelLarge,
                    fontWeight = FontWeight.Bold,
                    color = contentColor
                )
                Text(
                    text = feedback.message,
                    style = MaterialTheme.typography.bodySmall,
                    color = contentColor
                )
                if (!feedback.details.isNullOrBlank()) {
                    Text(
                        text = feedback.details,
                        style = MaterialTheme.typography.labelSmall,
                        color = contentColor.copy(alpha = 0.9f)
                    )
                }
            }
            IconButton(onClick = onDismiss) {
                Icon(
                    imageVector = Icons.Default.Close,
                    contentDescription = "Dismiss feedback",
                    tint = contentColor
                )
            }
        }
    }
}

@Composable
private fun DeckButtonTile(
    button: DeckButton,
    onClick: () -> Unit
) {
    Card(
        onClick = onClick,
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceVariant),
        modifier = Modifier
            .fillMaxWidth()
            .height(92.dp)
    ) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(12.dp),
            verticalArrangement = Arrangement.SpaceBetween
        ) {
            Text(
                text = button.label,
                style = MaterialTheme.typography.titleSmall,
                fontWeight = FontWeight.SemiBold,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis
            )
            Surface(
                color = MaterialTheme.colorScheme.surface.copy(alpha = 0.7f),
                shape = MaterialTheme.shapes.small
            ) {
                Text(
                    text = button.command.action,
                    style = MaterialTheme.typography.labelSmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.padding(horizontal = 8.dp, vertical = 3.dp)
                )
            }
        }
    }
}

@Composable
private fun EmptyDeckPlaceholder(
    status: ConnectionStatus,
    onOpenSettingsClick: () -> Unit,
    onConnectClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    Column(
        modifier = modifier.fillMaxWidth(),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        Text(
            text = status.toUi().emptyMessage,
            style = MaterialTheme.typography.bodyLarge,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
        Spacer(modifier = Modifier.height(12.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = onConnectClick) {
                Text("Retry")
            }
            OutlinedButton(onClick = onOpenSettingsClick) {
                Text("Open Settings")
            }
        }
    }
}

@Composable
private fun FullResetSection(onClick: () -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        HorizontalDivider()
        Button(
            onClick = onClick,
            colors = ButtonDefaults.buttonColors(
                containerColor = MaterialTheme.colorScheme.error,
                contentColor = MaterialTheme.colorScheme.onError
            ),
            modifier = Modifier
                .fillMaxWidth()
                .testTag("full-reset-button")
        ) {
            Icon(
                imageVector = Icons.Default.PowerSettingsNew,
                contentDescription = null,
                modifier = Modifier.size(18.dp)
            )
            Spacer(modifier = Modifier.size(8.dp))
            Text(
                text = "CHIUDI TUTTO",
                fontWeight = FontWeight.Bold
            )
        }
    }
}

@Composable
private fun FullResetConfirmationDialogs(
    step: FullResetConfirmationStep,
    onAdvanceToStep2: () -> Unit,
    onDismiss: () -> Unit,
    onConfirmFinal: () -> Unit
) {
    when (step) {
        FullResetConfirmationStep.None -> Unit
        FullResetConfirmationStep.Step1 -> {
            AlertDialog(
                onDismissRequest = onDismiss,
                modifier = Modifier.testTag("full-reset-step1-dialog"),
                title = { Text("CHIUDI TUTTO — Step 1 of 2") },
                text = {
                    Text(
                        "All open desktop apps—including web browsers and Safety Whitelist apps—" +
                            "will be asked to close gracefully, default audio will be restored, " +
                            "Clean will run, and the Deck will return to Idle."
                    )
                },
                confirmButton = {
                    Button(
                        onClick = onAdvanceToStep2,
                        modifier = Modifier.testTag("full-reset-step1-confirm")
                    ) {
                        Text("Continue")
                    }
                },
                dismissButton = {
                    TextButton(
                        onClick = onDismiss,
                        modifier = Modifier.testTag("full-reset-step1-cancel")
                    ) {
                        Text("Cancel")
                    }
                }
            )
        }
        FullResetConfirmationStep.Step2 -> {
            AlertDialog(
                onDismissRequest = onDismiss,
                modifier = Modifier.testTag("full-reset-step2-dialog"),
                title = { Text("Final Confirmation — Step 2 of 2") },
                text = {
                    Text("Are you sure you want to execute Full Reset (CHIUDI TUTTO) now?")
                },
                confirmButton = {
                    Button(
                        onClick = onConfirmFinal,
                        colors = ButtonDefaults.buttonColors(
                            containerColor = MaterialTheme.colorScheme.error,
                            contentColor = MaterialTheme.colorScheme.onError
                        ),
                        modifier = Modifier.testTag("full-reset-step2-confirm")
                    ) {
                        Text("Confirm CHIUDI TUTTO")
                    }
                },
                dismissButton = {
                    TextButton(
                        onClick = onDismiss,
                        modifier = Modifier.testTag("full-reset-step2-cancel")
                    ) {
                        Text("Cancel")
                    }
                }
            )
        }
    }
}

@Preview(showBackground = true)
@Composable
private fun DeckScreenConnectedPreview() {
    MobileStreamDeckTheme {
        DeckScreen(
            uiState = DeckUiState(
                settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "demo"),
                connectionStatus = ConnectionStatus.Connected,
                deckState = DeckState(
                    activeModeId = "dev",
                    availableModes = listOf(
                        DeckModeSummary(id = "idle", name = "Idle", icon = "home", isActive = false),
                        DeckModeSummary(id = "dev", name = "DEV", icon = "code", description = "Coding & terminal", isActive = true),
                        DeckModeSummary(id = "gaming", name = "Gaming", icon = "sports_esports", isActive = false)
                    ),
                    buttons = listOf(
                        DeckButton("1", "Volume +", "volume_up", CommandRequest("VolumeUp"), order = 1),
                        DeckButton("2", "Volume -", "volume_down", CommandRequest("VolumeDown"), order = 2),
                        DeckButton("3", "Clean PC", "cleaning_services", CommandRequest("Clean"), order = 3),
                        DeckButton("4", "CHIUDI TUTTO", "power_settings_new", CommandRequest("FullReset"), order = 4)
                    ),
                    updatedAt = "2026-11-24T16:00:00Z",
                    activeAudioDevice = AudioDeviceInfo("spk", "Desktop Speakers", isDefault = true)
                )
            ),
            onConnectClick = {},
            onDisconnectClick = {},
            onOpenSettingsClick = {}
        )
    }
}
