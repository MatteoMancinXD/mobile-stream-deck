using Microsoft.Extensions.Logging;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Result of attempting to switch the default Windows playback device.
/// </summary>
public sealed record AudioSwitchResult(
    bool Success,
    AudioDeviceInfo? ActiveDevice,
    string Message,
    string? ErrorCode = null);

/// <summary>
/// Resolves configured or explicit audio output device names and switches the default playback device.
/// </summary>
public sealed class AudioOutputService(
    IAudioDeviceService audioDevices,
    DeckConfigurationService configuration,
    ILogger<AudioOutputService>? logger = null)
{
    public AudioSwitchResult SwitchTo(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return new AudioSwitchResult(false, audioDevices.GetDefaultPlaybackDevice(), "Parameter 'target' is required.", "MISSING_PARAMETER");
        }

        var resolvedTarget = ResolveTargetName(target.Trim());
        if (string.IsNullOrWhiteSpace(resolvedTarget))
        {
            return new AudioSwitchResult(false, audioDevices.GetDefaultPlaybackDevice(), $"Configured audio device for '{target.Trim()}' is empty.", "AUDIO_DEVICE_NOT_FOUND");
        }

        var devices = audioDevices.GetPlaybackDevices();
        var match =
            devices.FirstOrDefault(d => string.Equals(d.Name, resolvedTarget, StringComparison.OrdinalIgnoreCase)) ??
            devices.FirstOrDefault(d => d.Name.Contains(resolvedTarget, StringComparison.OrdinalIgnoreCase));

        if (match is null)
        {
            var available = devices.Count > 0
                ? string.Join(", ", devices.Select(d => $"'{d.Name}'"))
                : "(none)";
            logger?.LogWarning(
                "Audio playback device '{Target}' was not found. Available playback devices: {AvailableDevices}",
                resolvedTarget,
                available);
            return new AudioSwitchResult(
                false,
                audioDevices.GetDefaultPlaybackDevice(),
                $"Audio playback device '{resolvedTarget}' was not found. Available devices: {available}.",
                "AUDIO_DEVICE_NOT_FOUND");
        }

        if (!audioDevices.TrySetDefaultPlaybackDevice(match.Id, out var errorMessage))
        {
            return new AudioSwitchResult(false, audioDevices.GetDefaultPlaybackDevice(), errorMessage ?? $"Failed to switch audio output to '{match.Name}'.", "AUDIO_SWITCH_FAILED");
        }

        var active = match with { IsDefault = true };
        return new AudioSwitchResult(true, active, $"Audio output switched to {active.Name}.");
    }

    private string ResolveTargetName(string target)
    {
        if (string.Equals(target, "toggle", StringComparison.OrdinalIgnoreCase))
        {
            var current = audioDevices.GetDefaultPlaybackDevice();
            return IsMatchingDevice(current, configuration.Current.GamingAudioDevice)
                ? configuration.Current.DefaultAudioDevice
                : configuration.Current.GamingAudioDevice;
        }

        if (string.Equals(target, "default", StringComparison.OrdinalIgnoreCase))
        {
            return configuration.Current.DefaultAudioDevice;
        }

        if (string.Equals(target, "gaming", StringComparison.OrdinalIgnoreCase))
        {
            return configuration.Current.GamingAudioDevice;
        }

        return target;
    }

    internal static bool IsMatchingDevice(AudioDeviceInfo? device, string? configuredName) =>
        device is not null &&
        !string.IsNullOrWhiteSpace(configuredName) &&
        (string.Equals(device.Name, configuredName, StringComparison.OrdinalIgnoreCase) ||
         device.Name.Contains(configuredName, StringComparison.OrdinalIgnoreCase));
}
