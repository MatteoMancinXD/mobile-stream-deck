package com.mobilestreamdeck.settings

import android.content.SharedPreferences

/**
 * Persists and loads [AgentSettings] locally on the device.
 */
interface SettingsRepository {
    fun load(): AgentSettings
    fun save(settings: AgentSettings)
}

/**
 * [SettingsRepository] backed by Android [SharedPreferences].
 */
class SharedPreferencesSettingsRepository(
    private val prefs: SharedPreferences
) : SettingsRepository {

    override fun load(): AgentSettings = AgentSettings(
        host = prefs.getString(KEY_HOST, AgentSettings.EMULATOR_HOST) ?: AgentSettings.EMULATOR_HOST,
        port = prefs.getInt(KEY_PORT, AgentSettings.DEFAULT_PORT),
        pairingToken = prefs.getString(KEY_PAIRING_TOKEN, "") ?: ""
    )

    override fun save(settings: AgentSettings) {
        prefs.edit()
            .putString(KEY_HOST, settings.host.trim())
            .putInt(KEY_PORT, settings.port)
            .putString(KEY_PAIRING_TOKEN, settings.pairingToken.trim())
            .apply()
    }

    private companion object {
        const val KEY_HOST = "pc_agent_host"
        const val KEY_PORT = "pc_agent_port"
        const val KEY_PAIRING_TOKEN = "pc_agent_pairing_token"
    }
}
