namespace MobileStreamDeck.Contracts;

/// <summary>
/// Request sent from a client (Android app, web tester, or cloud relay) to execute an action on the PC.
/// </summary>
public sealed record CommandRequest(
    ActionType Action,
    IReadOnlyDictionary<string, string>? Parameters = null,
    string? CommandId = null)
{
    /// <summary>
    /// Ensures a non-empty command identifier for correlating requests and responses.
    /// </summary>
    public string ResolveCommandId() =>
        string.IsNullOrWhiteSpace(CommandId) ? Guid.NewGuid().ToString("N") : CommandId;
}

/// <summary>
/// Result returned by the PC agent after executing (or rejecting) a <see cref="CommandRequest"/>.
/// </summary>
public sealed record CommandResult(
    string CommandId,
    ActionType Action,
    bool Success,
    string Message,
    string? ErrorCode = null,
    IReadOnlyDictionary<string, object?>? Data = null,
    DateTimeOffset Timestamp = default)
{
    public static CommandResult Ok(
        string commandId,
        ActionType action,
        string message,
        IReadOnlyDictionary<string, object?>? data = null) =>
        new(commandId, action, true, message, null, data, DateTimeOffset.UtcNow);

    public static CommandResult Fail(
        string commandId,
        ActionType action,
        string errorCode,
        string message) =>
        new(commandId, action, false, message, errorCode, null, DateTimeOffset.UtcNow);
}
