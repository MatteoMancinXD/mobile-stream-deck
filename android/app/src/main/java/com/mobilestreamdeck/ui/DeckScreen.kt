package com.mobilestreamdeck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.gestures.detectVerticalDragGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Chat
import androidx.compose.material.icons.automirrored.filled.VolumeDown
import androidx.compose.material.icons.automirrored.filled.VolumeOff
import androidx.compose.material.icons.automirrored.filled.VolumeUp
import androidx.compose.material.icons.filled.Analytics
import androidx.compose.material.icons.filled.Bedtime
import androidx.compose.material.icons.filled.Bolt
import androidx.compose.material.icons.filled.Calculate
import androidx.compose.material.icons.filled.ChevronLeft
import androidx.compose.material.icons.filled.ChevronRight
import androidx.compose.material.icons.filled.CleaningServices
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.DesktopWindows
import androidx.compose.material.icons.filled.EditNote
import androidx.compose.material.icons.filled.Headphones
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.MicOff
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.PlayCircle
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material.icons.filled.RestartAlt
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material.icons.filled.SkipNext
import androidx.compose.material.icons.filled.SkipPrevious
import androidx.compose.material.icons.filled.Speaker
import androidx.compose.material.icons.filled.Terminal
import androidx.compose.material.icons.filled.VideogameAsset
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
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
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import com.mobilestreamdeck.settings.AgentSettings
import com.mobilestreamdeck.settings.VolumeControlStyle
import com.mobilestreamdeck.transport.CommandActions
import com.mobilestreamdeck.transport.CommandRequest
import com.mobilestreamdeck.transport.ConnectionStatus
import com.mobilestreamdeck.transport.DeckButton
import com.mobilestreamdeck.transport.DeckModeSummary
import com.mobilestreamdeck.transport.DeckState
import com.mobilestreamdeck.ui.theme.MobileStreamDeckTheme

private const val EXPANDED_GRID_COLUMNS = 5
private const val COLLAPSED_GRID_COLUMNS = 6
private const val GRID_ROWS = 3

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
    onVolumeSliderChange: (Int) -> Unit = {},
    onVolumeMuteToggle: () -> Unit = {},
    onFullResetConfirm: () -> Unit = {},
    onDismissFeedback: () -> Unit = {},
    onDismissSystemStats: () -> Unit = {},
    modifier: Modifier = Modifier
) {
    var fullResetStep by remember { mutableStateOf(FullResetConfirmationStep.None) }
    var pendingPowerAction by remember { mutableStateOf<DeckButton?>(null) }
    var isSidebarCollapsed by rememberSaveable { mutableStateOf(false) }

    val state = uiState.deckState
    val gridColumns = if (isSidebarCollapsed) COLLAPSED_GRID_COLUMNS else EXPANDED_GRID_COLUMNS
    val maxGridButtons = gridColumns * GRID_ROWS
    val activeModeLabel = when {
        uiState.transitioningModeId != null -> "Transitioning..."
        state == null -> "Offline"
        else -> uiState.activeMode?.name ?: state.activeModeId
    }

    Row(
        modifier = modifier
            .fillMaxSize()
            .background(MaterialTheme.colorScheme.background)
            .padding(12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        if (isSidebarCollapsed) {
            CollapsedSidebarRail(
                status = uiState.connectionStatus,
                canFullReset = state != null,
                onExpandClick = { isSidebarCollapsed = false },
                onReconnectClick = onConnectClick,
                onOpenSettingsClick = onOpenSettingsClick,
                onFullResetClick = { fullResetStep = FullResetConfirmationStep.Step1 },
                modifier = Modifier
                    .width(54.dp)
                    .fillMaxHeight()
            )
        } else {
            LeftControlColumn(
                status = uiState.connectionStatus,
                activeModeLabel = activeModeLabel,
                modes = state?.availableModes.orEmpty(),
                transitioningModeId = uiState.transitioningModeId,
                canFullReset = state != null,
                onCollapseClick = { isSidebarCollapsed = true },
                onReconnectClick = onConnectClick,
                onOpenSettingsClick = onOpenSettingsClick,
                onSelectMode = onSelectMode,
                onFullResetClick = { fullResetStep = FullResetConfirmationStep.Step1 },
                modifier = Modifier
                    .width(196.dp)
                    .fillMaxHeight()
            )
        }

        Column(
            modifier = Modifier
                .weight(1f)
                .fillMaxHeight(),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            uiState.commandFeedback?.takeIf { it.isError }?.let { errorFeedback ->
                DeckErrorNotice(
                    feedback = errorFeedback,
                    onDismiss = onDismissFeedback
                )
            }

            if (state == null) {
                EmptyDeckPlaceholder(
                    status = uiState.connectionStatus,
                    onOpenSettingsClick = onOpenSettingsClick,
                    onConnectClick = onConnectClick,
                    modifier = Modifier.weight(1f)
                )
            } else {
                val useVerticalSlider = uiState.settings.volumeControlStyle == VolumeControlStyle.VERTICAL_SLIDER
                val gridButtons = state.buttons
                    .filterNot { button ->
                        button.command.action.equals(CommandActions.FULL_RESET, ignoreCase = true) ||
                            (useVerticalSlider && isVolumeStepAction(button.command.action))
                    }
                    .sortedBy { it.order }
                    .take(maxGridButtons)

                Row(
                    modifier = Modifier
                        .weight(1f)
                        .fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    DeckButtonGrid(
                        buttons = gridButtons,
                        columns = gridColumns,
                        onButtonClick = { button ->
                            if (requiresOneStepConfirmation(button.command.action)) {
                                pendingPowerAction = button
                            } else {
                                onQuickActionClick(button)
                            }
                        },
                        modifier = Modifier
                            .weight(1f)
                            .fillMaxHeight()
                    )

                    if (useVerticalSlider) {
                        VerticalVolumeSliderPanel(
                            volumePercent = uiState.effectiveVolumePercent,
                            isMuted = state.isMuted,
                            onVolumeChange = onVolumeSliderChange,
                            onMuteToggle = onVolumeMuteToggle,
                            modifier = Modifier
                                .width(68.dp)
                                .fillMaxHeight()
                        )
                    }
                }
            }
        }
    }

    pendingPowerAction?.let { powerButton ->
        PowerActionConfirmationDialog(
            button = powerButton,
            onDismiss = { pendingPowerAction = null },
            onConfirm = {
                pendingPowerAction = null
                onQuickActionClick(powerButton)
            }
        )
    }

    FullResetConfirmationDialogs(
        step = fullResetStep,
        onAdvanceToStep2 = { fullResetStep = FullResetConfirmationStep.Step2 },
        onDismiss = { fullResetStep = FullResetConfirmationStep.None },
        onConfirmFinal = {
            fullResetStep = FullResetConfirmationStep.None
            onFullResetConfirm()
        }
    )

    uiState.systemStats?.let { stats ->
        SystemStatsDialog(
            stats = stats,
            onDismiss = onDismissSystemStats
        )
    }
}

@Composable
private fun CollapsedSidebarRail(
    status: ConnectionStatus,
    canFullReset: Boolean,
    onExpandClick: () -> Unit,
    onReconnectClick: () -> Unit,
    onOpenSettingsClick: () -> Unit,
    onFullResetClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    val statusUi = status.toUi()
    val canTapToReconnect = status == ConnectionStatus.Disconnected ||
        status is ConnectionStatus.AuthError ||
        status is ConnectionStatus.Error

    Surface(
        color = MaterialTheme.colorScheme.surface,
        shape = RoundedCornerShape(14.dp),
        modifier = modifier.testTag("collapsed-sidebar-rail")
    ) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(vertical = 10.dp, horizontal = 6.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            IconButton(
                onClick = onExpandClick,
                modifier = Modifier
                    .size(34.dp)
                    .testTag("toggle-sidebar-button")
            ) {
                Icon(
                    imageVector = Icons.Default.ChevronRight,
                    contentDescription = "Expand sidebar",
                    tint = MaterialTheme.colorScheme.onSurfaceVariant,
                    modifier = Modifier.size(22.dp)
                )
            }

            Box(
                modifier = Modifier
                    .size(14.dp)
                    .clip(CircleShape)
                    .background(statusUi.dotColor)
                    .clickable(
                        enabled = canTapToReconnect,
                        role = Role.Button,
                        onClickLabel = "Reconnect to PC Agent",
                        onClick = onReconnectClick
                    )
                    .testTag("connection-status-dot")
            )

            Spacer(modifier = Modifier.weight(1f))

            IconButton(
                onClick = onOpenSettingsClick,
                modifier = Modifier
                    .size(34.dp)
                    .testTag("open-settings-button")
            ) {
                Icon(
                    imageVector = Icons.Default.Settings,
                    contentDescription = "Settings",
                    tint = MaterialTheme.colorScheme.onSurfaceVariant,
                    modifier = Modifier.size(20.dp)
                )
            }

            Surface(
                onClick = onFullResetClick,
                enabled = canFullReset,
                color = MaterialTheme.colorScheme.error,
                contentColor = MaterialTheme.colorScheme.onError,
                shape = RoundedCornerShape(10.dp),
                modifier = Modifier
                    .size(38.dp)
                    .testTag("full-reset-button")
            ) {
                Box(contentAlignment = Alignment.Center) {
                    Icon(
                        imageVector = Icons.Default.PowerSettingsNew,
                        contentDescription = "CHIUDI TUTTO",
                        modifier = Modifier.size(20.dp)
                    )
                }
            }
        }
    }
}

@Composable
private fun LeftControlColumn(
    status: ConnectionStatus,
    activeModeLabel: String,
    modes: List<DeckModeSummary>,
    transitioningModeId: String?,
    canFullReset: Boolean,
    onCollapseClick: () -> Unit,
    onReconnectClick: () -> Unit,
    onOpenSettingsClick: () -> Unit,
    onSelectMode: (String) -> Unit,
    onFullResetClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    Surface(
        color = MaterialTheme.colorScheme.surface,
        shape = RoundedCornerShape(14.dp),
        modifier = modifier
    ) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(10.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            MinimalDeckHeader(
                status = status,
                activeModeLabel = activeModeLabel,
                onCollapseClick = onCollapseClick,
                onReconnectClick = onReconnectClick,
                onOpenSettingsClick = onOpenSettingsClick
            )

            Column(
                modifier = Modifier
                    .weight(1f)
                    .fillMaxWidth(),
                verticalArrangement = Arrangement.spacedBy(6.dp, Alignment.CenterVertically)
            ) {
                modes.take(4).forEach { mode ->
                    val isTransitioning = transitioningModeId?.equals(mode.id, ignoreCase = true) == true
                    FilterChip(
                        selected = mode.isActive,
                        enabled = transitioningModeId == null,
                        onClick = { onSelectMode(mode.id) },
                        leadingIcon = if (isTransitioning) {
                            {
                                CircularProgressIndicator(
                                    modifier = Modifier
                                        .size(14.dp)
                                        .testTag("mode-progress-${mode.id.lowercase()}"),
                                    strokeWidth = 2.dp
                                )
                            }
                        } else {
                            null
                        },
                        label = {
                            Text(
                                text = mode.name,
                                maxLines = 1,
                                overflow = TextOverflow.Ellipsis,
                                fontWeight = if (mode.isActive) FontWeight.Bold else FontWeight.Medium
                            )
                        },
                        colors = FilterChipDefaults.filterChipColors(
                            selectedContainerColor = MaterialTheme.colorScheme.primaryContainer,
                            selectedLabelColor = MaterialTheme.colorScheme.onPrimaryContainer
                        ),
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(38.dp)
                            .testTag("mode-chip-${mode.id.lowercase()}")
                    )
                }
            }

            Button(
                onClick = onFullResetClick,
                enabled = canFullReset,
                colors = ButtonDefaults.buttonColors(
                    containerColor = MaterialTheme.colorScheme.error,
                    contentColor = MaterialTheme.colorScheme.onError
                ),
                shape = RoundedCornerShape(10.dp),
                modifier = Modifier
                    .fillMaxWidth()
                    .height(42.dp)
                    .testTag("full-reset-button")
            ) {
                Icon(
                    imageVector = Icons.Default.PowerSettingsNew,
                    contentDescription = null,
                    modifier = Modifier.size(16.dp)
                )
                Spacer(modifier = Modifier.width(6.dp))
                Text(
                    text = "CHIUDI TUTTO",
                    style = MaterialTheme.typography.labelLarge,
                    fontWeight = FontWeight.Bold,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
        }
    }
}

@Composable
private fun MinimalDeckHeader(
    status: ConnectionStatus,
    activeModeLabel: String,
    onCollapseClick: () -> Unit,
    onReconnectClick: () -> Unit,
    onOpenSettingsClick: () -> Unit
) {
    val statusUi = status.toUi()
    val canTapToReconnect = status == ConnectionStatus.Disconnected ||
        status is ConnectionStatus.AuthError ||
        status is ConnectionStatus.Error

    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(6.dp)
    ) {
        Box(
            modifier = Modifier
                .size(14.dp)
                .clip(CircleShape)
                .background(statusUi.dotColor)
                .clickable(
                    enabled = canTapToReconnect,
                    role = Role.Button,
                    onClickLabel = "Reconnect to PC Agent",
                    onClick = onReconnectClick
                )
                .testTag("connection-status-dot")
        )

        Text(
            text = activeModeLabel,
            style = MaterialTheme.typography.titleSmall,
            fontWeight = FontWeight.Bold,
            color = MaterialTheme.colorScheme.onSurface,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
            modifier = Modifier
                .weight(1f)
                .testTag("active-mode-indicator")
        )

        IconButton(
            onClick = onOpenSettingsClick,
            modifier = Modifier
                .size(30.dp)
                .testTag("open-settings-button")
        ) {
            Icon(
                imageVector = Icons.Default.Settings,
                contentDescription = "Settings",
                tint = MaterialTheme.colorScheme.onSurfaceVariant,
                modifier = Modifier.size(18.dp)
            )
        }

        IconButton(
            onClick = onCollapseClick,
            modifier = Modifier
                .size(30.dp)
                .testTag("toggle-sidebar-button")
        ) {
            Icon(
                imageVector = Icons.Default.ChevronLeft,
                contentDescription = "Collapse sidebar",
                tint = MaterialTheme.colorScheme.onSurfaceVariant,
                modifier = Modifier.size(20.dp)
            )
        }
    }
}

@Composable
private fun DeckButtonGrid(
    buttons: List<DeckButton>,
    columns: Int,
    onButtonClick: (DeckButton) -> Unit,
    modifier: Modifier = Modifier
) {
    Column(
        modifier = modifier.testTag("deck-grid"),
        verticalArrangement = Arrangement.spacedBy(8.dp)
    ) {
        for (rowIndex in 0 until GRID_ROWS) {
            Row(
                modifier = Modifier
                    .weight(1f)
                    .fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                for (colIndex in 0 until columns) {
                    val itemIndex = rowIndex * columns + colIndex
                    val button = buttons.getOrNull(itemIndex)
                    if (button != null) {
                        DeckButtonTile(
                            button = button,
                            onClick = { onButtonClick(button) },
                            modifier = Modifier
                                .weight(1f)
                                .fillMaxHeight()
                        )
                    } else {
                        Spacer(
                            modifier = Modifier
                                .weight(1f)
                                .fillMaxHeight()
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun VerticalVolumeSliderPanel(
    volumePercent: Int,
    isMuted: Boolean,
    onVolumeChange: (Int) -> Unit,
    onMuteToggle: () -> Unit,
    modifier: Modifier = Modifier
) {
    val clampedPercent = volumePercent.coerceIn(0, 100)
    val fraction = clampedPercent / 100f
    val activeColor = if (isMuted) {
        MaterialTheme.colorScheme.onSurfaceVariant
    } else {
        MaterialTheme.colorScheme.primary
    }

    Surface(
        color = MaterialTheme.colorScheme.surface,
        shape = RoundedCornerShape(14.dp),
        modifier = modifier.testTag("volume-slider-panel")
    ) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(vertical = 10.dp, horizontal = 8.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Text(
                text = if (isMuted) "MUTED" else "${clampedPercent}%",
                style = MaterialTheme.typography.labelMedium,
                fontWeight = FontWeight.Bold,
                color = if (isMuted) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface,
                maxLines = 1,
                modifier = Modifier.testTag("volume-percent-label")
            )

            BoxWithConstraints(
                modifier = Modifier
                    .weight(1f)
                    .fillMaxWidth()
                    .semantics {
                        progressBarRangeInfo = ProgressBarRangeInfo(
                            current = clampedPercent.toFloat(),
                            range = 0f..100f
                        )
                    }
                    .testTag("volume-slider-control")
                    .pointerInput(Unit) {
                        detectTapGestures { offset ->
                            onVolumeChange(offsetToVolumePercent(offset.y, size.height))
                        }
                    }
                    .pointerInput(Unit) {
                        detectVerticalDragGestures { change, _ ->
                            change.consume()
                            onVolumeChange(offsetToVolumePercent(change.position.y, size.height))
                        }
                    },
                contentAlignment = Alignment.Center
            ) {
                val trackHeight = maxHeight
                val fillHeight = trackHeight * fraction

                Box(
                    modifier = Modifier
                        .width(14.dp)
                        .fillMaxHeight()
                        .clip(RoundedCornerShape(999.dp))
                        .background(MaterialTheme.colorScheme.surfaceVariant),
                    contentAlignment = Alignment.BottomCenter
                ) {
                    Box(
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(fillHeight)
                            .clip(RoundedCornerShape(999.dp))
                            .background(activeColor)
                    )
                }

                val thumbSize = 22.dp
                val thumbOffsetFromBottom = ((trackHeight - thumbSize) * fraction).coerceAtLeast(0.dp)
                Box(
                    modifier = Modifier
                        .align(Alignment.BottomCenter)
                        .padding(bottom = thumbOffsetFromBottom)
                        .size(thumbSize)
                        .clip(CircleShape)
                        .background(activeColor)
                        .border(2.dp, MaterialTheme.colorScheme.surface, CircleShape)
                )
            }

            IconButton(
                onClick = onMuteToggle,
                modifier = Modifier
                    .size(36.dp)
                    .testTag("volume-mute-toggle")
            ) {
                Icon(
                    imageVector = if (isMuted) Icons.AutoMirrored.Filled.VolumeOff else Icons.AutoMirrored.Filled.VolumeUp,
                    contentDescription = if (isMuted) "Unmute volume" else "Mute volume",
                    tint = if (isMuted) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.primary
                )
            }
        }
    }
}

private fun offsetToVolumePercent(offsetY: Float, heightPx: Int): Int =
    ((1f - (offsetY / heightPx.coerceAtLeast(1))) * 100f)
        .toInt()
        .coerceIn(0, 100)

private fun isVolumeStepAction(action: String): Boolean =
    action.equals(CommandActions.VOLUME_DOWN, ignoreCase = true) ||
        action.equals(CommandActions.VOLUME_UP, ignoreCase = true)

@Composable
private fun DeckButtonTile(
    button: DeckButton,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    val accentColor = remember(button.accentColorHex) {
        parseHexColorOrNull(button.accentColorHex)
    }
    val borderColor = accentColor?.copy(alpha = 0.45f) ?: Color.Transparent

    Card(
        onClick = onClick,
        shape = RoundedCornerShape(12.dp),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceVariant),
        modifier = modifier
            .border(width = 1.dp, color = borderColor, shape = RoundedCornerShape(12.dp))
            .testTag("deck-tile-${button.id}")
    ) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(horizontal = 6.dp, vertical = 8.dp),
            verticalArrangement = Arrangement.Center,
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Icon(
                imageVector = resolveDeckButtonIcon(button),
                contentDescription = button.label,
                tint = accentColor ?: MaterialTheme.colorScheme.onSurface,
                modifier = Modifier.size(30.dp)
            )
            Spacer(modifier = Modifier.height(6.dp))
            Text(
                text = button.label,
                style = MaterialTheme.typography.labelMedium,
                fontWeight = FontWeight.Medium,
                color = MaterialTheme.colorScheme.onSurface,
                textAlign = TextAlign.Center,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
        }
    }
}

@Composable
private fun DeckErrorNotice(
    feedback: CommandFeedback,
    onDismiss: () -> Unit
) {
    Card(
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.errorContainer),
        modifier = Modifier
            .fillMaxWidth()
            .testTag("deck-error-notice")
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 12.dp, vertical = 6.dp),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text(
                text = "${feedback.title}: ${feedback.message}",
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onErrorContainer,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
                modifier = Modifier.weight(1f)
            )
            IconButton(
                onClick = onDismiss,
                modifier = Modifier.size(28.dp)
            ) {
                Icon(
                    imageVector = Icons.Default.Close,
                    contentDescription = "Dismiss error",
                    tint = MaterialTheme.colorScheme.onErrorContainer,
                    modifier = Modifier.size(16.dp)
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
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center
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
private fun PowerActionConfirmationDialog(
    button: DeckButton,
    onDismiss: () -> Unit,
    onConfirm: () -> Unit
) {
    val actionLabel = button.label.ifBlank { button.command.action }
    AlertDialog(
        onDismissRequest = onDismiss,
        modifier = Modifier.testTag("power-confirm-dialog"),
        title = { Text("Confirm $actionLabel") },
        text = { Text("Are you sure you want to $actionLabel your PC now?") },
        confirmButton = {
            Button(
                onClick = onConfirm,
                colors = ButtonDefaults.buttonColors(
                    containerColor = MaterialTheme.colorScheme.error,
                    contentColor = MaterialTheme.colorScheme.onError
                ),
                modifier = Modifier.testTag("power-confirm-button")
            ) {
                Text("Confirm")
            }
        },
        dismissButton = {
            TextButton(
                onClick = onDismiss,
                modifier = Modifier.testTag("power-cancel-button")
            ) {
                Text("Cancel")
            }
        }
    )
}

@Composable
private fun SystemStatsDialog(
    stats: SystemStatsUi,
    onDismiss: () -> Unit
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        modifier = Modifier.testTag("system-stats-dialog"),
        title = {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                Icon(
                    imageVector = Icons.Default.Analytics,
                    contentDescription = null,
                    tint = MaterialTheme.colorScheme.primary
                )
                Text("System Stats")
            }
        },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                SystemStatsRow(label = "Host", value = stats.host)
                SystemStatsRow(label = "Agent RAM", value = stats.agentRam)
                SystemStatsRow(label = "CPUs", value = stats.cpus)
                SystemStatsRow(label = "Uptime", value = stats.uptime)
                stats.activeAudioDevice?.let { audio ->
                    SystemStatsRow(label = "Audio", value = audio)
                }
            }
        },
        confirmButton = {
            TextButton(
                onClick = onDismiss,
                modifier = Modifier.testTag("system-stats-close-button")
            ) {
                Text("Close")
            }
        }
    )
}

@Composable
private fun SystemStatsRow(
    label: String,
    value: String
) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically
    ) {
        Text(
            text = label,
            style = MaterialTheme.typography.bodyMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
        Text(
            text = value,
            style = MaterialTheme.typography.bodyMedium,
            fontWeight = FontWeight.SemiBold,
            color = MaterialTheme.colorScheme.onSurface
        )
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

private fun requiresOneStepConfirmation(action: String): Boolean =
    action.equals(CommandActions.RESTART_PC, ignoreCase = true) ||
        action.equals(CommandActions.SHUTDOWN_PC, ignoreCase = true)

private fun resolveDeckButtonIcon(button: DeckButton): ImageVector =
    when (button.icon.lowercase()) {
        "volume_down" -> Icons.AutoMirrored.Filled.VolumeDown
        "volume_up" -> Icons.AutoMirrored.Filled.VolumeUp
        "volume_off" -> Icons.AutoMirrored.Filled.VolumeOff
        "skip_previous" -> Icons.Default.SkipPrevious
        "play_pause" -> Icons.Default.PlayArrow
        "skip_next" -> Icons.Default.SkipNext
        "cleaning_services" -> Icons.Default.CleaningServices
        "monitoring" -> Icons.Default.Analytics
        "lock" -> Icons.Default.Lock
        "bedtime" -> Icons.Default.Bedtime
        "restart_alt" -> Icons.Default.RestartAlt
        "power_settings_new" -> Icons.Default.PowerSettingsNew
        "terminal" -> Icons.Default.Terminal
        "mic_off" -> Icons.Default.MicOff
        "chat" -> Icons.AutoMirrored.Filled.Chat
        "music_note" -> Icons.Default.MusicNote
        "play_circle" -> Icons.Default.PlayCircle
        "headphones", "headset" -> Icons.Default.Headphones
        "speaker" -> Icons.Default.Speaker
        "videogame_asset" -> Icons.Default.VideogameAsset
        "edit_note" -> Icons.Default.EditNote
        "calculate" -> Icons.Default.Calculate
        "desktop_windows" -> Icons.Default.DesktopWindows
        else -> Icons.Default.Bolt
    }

private fun parseHexColorOrNull(hex: String?): Color? {
    val clean = hex?.trim()?.removePrefix("#") ?: return null
    if (clean.length != 6 && clean.length != 8) return null
    val value = clean.toLongOrNull(16) ?: return null
    val argb = if (clean.length == 6) (0xFF000000L or value) else value
    return Color(argb)
}

private data class ConnectionStatusUi(
    val dotColor: Color,
    val emptyMessage: String
)

private fun ConnectionStatus.toUi(): ConnectionStatusUi = when (this) {
    ConnectionStatus.Connected -> ConnectionStatusUi(
        dotColor = Color(0xFF22C55E),
        emptyMessage = "Connected. Waiting for DeckState..."
    )
    ConnectionStatus.Connecting -> ConnectionStatusUi(
        dotColor = Color(0xFFF59E0B),
        emptyMessage = "Connecting to PC Agent..."
    )
    ConnectionStatus.Disconnected -> ConnectionStatusUi(
        dotColor = Color(0xFFEF4444),
        emptyMessage = "Not connected to PC Agent. Tap Retry or the red status dot."
    )
    is ConnectionStatus.AuthError -> ConnectionStatusUi(
        dotColor = Color(0xFFEF4444),
        emptyMessage = "Authentication failed. Check your Pairing Token in Settings."
    )
    is ConnectionStatus.Error -> ConnectionStatusUi(
        dotColor = Color(0xFFEF4444),
        emptyMessage = "Could not reach PC Agent. Verify host, port, and that the agent is running."
    )
}

@Preview(widthDp = 840, heightDp = 390, showBackground = true)
@Composable
private fun DeckScreenLandscapePreview() {
    MobileStreamDeckTheme {
        DeckScreen(
            uiState = DeckUiState(
                settings = AgentSettings(host = "10.0.2.2", port = 5284, pairingToken = "demo"),
                connectionStatus = ConnectionStatus.Connected,
                deckState = DeckState(
                    activeModeId = "gaming",
                    availableModes = listOf(
                        DeckModeSummary("idle", "Idle", "home", isActive = false),
                        DeckModeSummary("gaming", "Gaming", "sports_esports", isActive = true),
                        DeckModeSummary("dev", "DEV", "code", isActive = false),
                        DeckModeSummary("studio", "Studio", "school", isActive = false)
                    ),
                    buttons = listOf(
                        DeckButton("vol-down", "Volume -", "volume_down", CommandRequest("VolumeDown"), order = 1, accentColorHex = "#38BDF8"),
                        DeckButton("vol-up", "Volume +", "volume_up", CommandRequest("VolumeUp"), order = 2, accentColorHex = "#38BDF8"),
                        DeckButton("vol-mute", "Mute", "volume_off", CommandRequest("VolumeMute"), order = 3, accentColorHex = "#F43F5E"),
                        DeckButton("media-prev", "Prev", "skip_previous", CommandRequest("MediaPrevious"), order = 4, accentColorHex = "#10B981"),
                        DeckButton("media-play", "Play/Pause", "play_pause", CommandRequest("MediaPlayPause"), order = 5, accentColorHex = "#10B981"),
                        DeckButton("media-next", "Next", "skip_next", CommandRequest("MediaNext"), order = 6, accentColorHex = "#10B981"),
                        DeckButton("game-discord", "Discord", "chat", CommandRequest("LaunchApp"), order = 30, accentColorHex = "#6366F1"),
                        DeckButton("game-spotify", "Spotify", "music_note", CommandRequest("LaunchApp"), order = 31, accentColorHex = "#22C55E"),
                        DeckButton("game-overlay", "Game Bar", "videogame_asset", CommandRequest("KeyCombo"), order = 32, accentColorHex = "#6366F1"),
                        DeckButton("sys-clean", "Clean", "cleaning_services", CommandRequest("Clean"), order = 80, accentColorHex = "#10B981"),
                        DeckButton("sys-stats", "System Stats", "monitoring", CommandRequest("GetSystemStats"), order = 90, accentColorHex = "#A855F7"),
                        DeckButton("sys-lock", "Lock PC", "lock", CommandRequest(CommandActions.LOCK_SCREEN), order = 99, accentColorHex = "#EF4444"),
                        DeckButton("sys-sleep", "Sleep", "bedtime", CommandRequest(CommandActions.SLEEP_PC), order = 100, accentColorHex = "#6366F1"),
                        DeckButton("sys-restart", "Restart", "restart_alt", CommandRequest(CommandActions.RESTART_PC), order = 101, accentColorHex = "#F59E0B"),
                        DeckButton("sys-shutdown", "Shutdown", "power_settings_new", CommandRequest(CommandActions.SHUTDOWN_PC), order = 102, accentColorHex = "#EF4444")
                    )
                )
            ),
            onConnectClick = {},
            onDisconnectClick = {},
            onOpenSettingsClick = {}
        )
    }
}
