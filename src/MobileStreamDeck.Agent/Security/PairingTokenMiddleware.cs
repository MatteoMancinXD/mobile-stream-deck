using System.Security.Cryptography;
using System.Text;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Security;

/// <summary>
/// Rejects requests to protected routes (<c>/api/*</c> and the SignalR hub) that do not carry the
/// configured Pairing Token (ADR-0004). <c>/health</c> and the static web tester stay public.
/// </summary>
public sealed class PairingTokenMiddleware(RequestDelegate next, DeckConfigurationService configuration)
{
    public const string HeaderName = "X-Pairing-Token";

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsProtected(context.Request.Path) && !HasValidToken(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "A valid Pairing Token is required." });
            return;
        }

        await next(context);
    }

    private static bool IsProtected(PathString path) =>
        path.StartsWithSegments("/api") || path.StartsWithSegments(DeckHubContract.HubRoute);

    private bool HasValidToken(HttpRequest request)
    {
        var presented = ReadPresentedToken(request);
        return presented is not null && TokensMatch(presented, configuration.Current.PairingToken);
    }

    private static string? ReadPresentedToken(HttpRequest request)
    {
        if (request.Headers.TryGetValue(HeaderName, out var header) && !string.IsNullOrEmpty(header))
        {
            return header.ToString();
        }

        var authorization = request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authorization["Bearer ".Length..].Trim();
        }

        // Browsers cannot set headers on WebSocket/SSE requests, so SignalR sends the token as a query value.
        if (request.Path.StartsWithSegments(DeckHubContract.HubRoute) &&
            request.Query.TryGetValue("access_token", out var queryToken) &&
            !string.IsNullOrEmpty(queryToken))
        {
            return queryToken.ToString();
        }

        return null;
    }

    private static bool TokensMatch(string presented, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(presented), Encoding.UTF8.GetBytes(expected));
}
