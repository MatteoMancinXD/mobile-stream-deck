namespace MobileStreamDeck.Contracts;

/// <summary>
/// Shared SignalR hub route and client-side event contract.
/// </summary>
public static class DeckHubContract
{
    public const string HubRoute = "/hubs/deck";
}

/// <summary>
/// Strongly-typed SignalR client callbacks invoked by the PC agent.
/// </summary>
public interface IDeckHubClient
{
    Task CommandExecuted(CommandResult result);
    Task DeckStateChanged(DeckState state);
}
