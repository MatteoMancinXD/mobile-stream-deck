using System.Security.Cryptography;
using System.Text.Json;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Owns the Deck Configuration: loads it from a local JSON file (creating it with defaults and a
/// generated Pairing Token when missing), serves the current snapshot and persists every update.
/// </summary>
public sealed class DeckConfigurationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly object _sync = new();
    private readonly string _path;
    private DeckConfiguration _current;

    public DeckConfigurationService(string path)
    {
        _path = path;
        _current = Load();
    }

    public string FilePath => _path;

    public DeckConfiguration Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    /// <summary>
    /// Replaces the Deck Configuration and persists it immediately, unless it is invalid.
    /// </summary>
    /// <returns><c>null</c> when the update was applied, otherwise the validation error.</returns>
    public string? TryUpdate(DeckConfiguration configuration)
    {
        var error = Validate(configuration);
        if (error is not null)
        {
            return error;
        }

        lock (_sync)
        {
            Save(configuration);
            _current = configuration;
        }

        return null;
    }

    private static string? Validate(DeckConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration.PairingToken))
        {
            return "PairingToken must not be blank.";
        }

        if (!configuration.LauncherPresets.Any(p =>
                string.Equals(p.Id, configuration.SelectedGamingLauncherId, StringComparison.OrdinalIgnoreCase)))
        {
            return $"SelectedGamingLauncherId '{configuration.SelectedGamingLauncherId}' does not match any Launcher Preset.";
        }

        return null;
    }

    private DeckConfiguration Load()
    {
        var loaded = File.Exists(_path)
            ? JsonSerializer.Deserialize<DeckConfiguration>(File.ReadAllText(_path), JsonOptions) ?? new DeckConfiguration()
            : new DeckConfiguration();

        if (string.IsNullOrWhiteSpace(loaded.PairingToken))
        {
            loaded = loaded with { PairingToken = GenerateToken() };
        }

        Save(loaded);
        return loaded;
    }

    private void Save(DeckConfiguration configuration)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_path, JsonSerializer.Serialize(configuration, JsonOptions));
    }

    private static string GenerateToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
}
