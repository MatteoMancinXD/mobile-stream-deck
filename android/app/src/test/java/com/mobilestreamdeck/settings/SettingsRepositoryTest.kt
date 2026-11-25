package com.mobilestreamdeck.settings

import android.content.SharedPreferences
import org.junit.Assert.assertEquals
import org.junit.Test

class SettingsRepositoryTest {

    @Test
    fun `loads emulator preset defaults when nothing is saved`() {
        val prefs = InMemorySharedPreferences()
        val repository = SharedPreferencesSettingsRepository(prefs)

        val loaded = repository.load()

        assertEquals(AgentSettings.EMULATOR_HOST, loaded.host)
        assertEquals(AgentSettings.DEFAULT_PORT, loaded.port)
        assertEquals("", loaded.pairingToken)
        assertEquals(VolumeControlStyle.VERTICAL_SLIDER, loaded.volumeControlStyle)
    }

    @Test
    fun `persists and reloads host port pairing token and volumeControlStyle`() {
        val prefs = InMemorySharedPreferences()
        val repository = SharedPreferencesSettingsRepository(prefs)
        val expected = AgentSettings(
            host = "192.168.1.42",
            port = 5284,
            pairingToken = "secret-token-123",
            volumeControlStyle = VolumeControlStyle.BUTTONS
        )

        repository.save(expected)
        val reloaded = SharedPreferencesSettingsRepository(prefs).load()

        assertEquals(expected, reloaded)
    }

    @Test
    fun `emulatorPreset returns 10_0_2_2 on port 5284 while preserving token`() {
        val current = AgentSettings(
            host = "192.168.1.42",
            port = 9999,
            pairingToken = "my-token"
        )

        val preset = current.withEmulatorPreset()

        assertEquals("10.0.2.2", preset.host)
        assertEquals(5284, preset.port)
        assertEquals("my-token", preset.pairingToken)
    }
}

private class InMemorySharedPreferences : SharedPreferences {
    private val data = mutableMapOf<String, Any?>()

    override fun getAll(): MutableMap<String, *> = data.toMutableMap()
    override fun getString(key: String?, defValue: String?): String? =
        (data[key] as? String) ?: defValue

    override fun getStringSet(key: String?, defValues: MutableSet<String>?): MutableSet<String>? =
        @Suppress("UNCHECKED_CAST")
        (data[key] as? MutableSet<String>) ?: defValues

    override fun getInt(key: String?, defValue: Int): Int =
        (data[key] as? Int) ?: defValue

    override fun getLong(key: String?, defValue: Long): Long =
        (data[key] as? Long) ?: defValue

    override fun getFloat(key: String?, defValue: Float): Float =
        (data[key] as? Float) ?: defValue

    override fun getBoolean(key: String?, defValue: Boolean): Boolean =
        (data[key] as? Boolean) ?: defValue

    override fun contains(key: String?): Boolean = data.containsKey(key)

    override fun edit(): SharedPreferences.Editor = object : SharedPreferences.Editor {
        private val pending = mutableMapOf<String, Any?>()
        private var clearRequested = false

        override fun putString(key: String?, value: String?) = apply {
            if (key != null) pending[key] = value
        }

        override fun putStringSet(key: String?, values: MutableSet<String>?) = apply {
            if (key != null) pending[key] = values
        }

        override fun putInt(key: String?, value: Int) = apply {
            if (key != null) pending[key] = value
        }

        override fun putLong(key: String?, value: Long) = apply {
            if (key != null) pending[key] = value
        }

        override fun putFloat(key: String?, value: Float) = apply {
            if (key != null) pending[key] = value
        }

        override fun putBoolean(key: String?, value: Boolean) = apply {
            if (key != null) pending[key] = value
        }

        override fun remove(key: String?) = apply {
            if (key != null) pending[key] = null
        }

        override fun clear() = apply { clearRequested = true }

        override fun commit(): Boolean {
            apply()
            return true
        }

        override fun apply() {
            if (clearRequested) data.clear()
            pending.forEach { (k, v) ->
                if (v == null) data.remove(k) else data[k] = v
            }
        }
    }

    override fun registerOnSharedPreferenceChangeListener(listener: SharedPreferences.OnSharedPreferenceChangeListener?) {}
    override fun unregisterOnSharedPreferenceChangeListener(listener: SharedPreferences.OnSharedPreferenceChangeListener?) {}
}
