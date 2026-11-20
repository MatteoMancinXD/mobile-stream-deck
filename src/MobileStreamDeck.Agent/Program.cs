using Microsoft.AspNetCore.SignalR;
using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddSingleton<IInputSender, WindowsInputSender>();
builder.Services.AddSingleton<ISystemActions, WindowsSystemActions>();
builder.Services.AddSingleton<IProcessLauncher, DefaultProcessLauncher>();

builder.Services.AddSingleton<ICommandHandler, MediaVolumeCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, KeyComboCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, LaunchAppCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, SystemCommandHandler>();

builder.Services.AddSingleton<CommandDispatcher>();
builder.Services.AddSingleton<DeckProfileService>();

var app = builder.Build();

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "MobileStreamDeck.Agent" }));

app.MapGet("/api/deck/state", (DeckProfileService profiles) =>
    Results.Ok(profiles.GetCurrentState()));

app.MapPost("/api/deck/modes", async (
    string[] modeIds,
    DeckProfileService profiles,
    CommandDispatcher dispatcher,
    IHubContext<DeckHub, IDeckHubClient> hub,
    CancellationToken ct) =>
{
    var (state, results) = await profiles.SetActiveModesAsync(modeIds, dispatcher, ct);
    await hub.Clients.All.DeckStateChanged(state);
    return Results.Ok(new { state, activationResults = results });
});

app.MapPost("/api/commands", async (
    CommandRequest request,
    CommandDispatcher dispatcher,
    DeckProfileService profiles,
    IHubContext<DeckHub, IDeckHubClient> hub,
    CancellationToken ct) =>
{
    if (request.Action == ActionType.SetModes)
    {
        var modeIds = request.Parameters is not null &&
                      request.Parameters.TryGetValue("modeIds", out var rawModes)
            ? rawModes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

        var (state, _) = await profiles.SetActiveModesAsync(modeIds, dispatcher, ct);
        await hub.Clients.All.DeckStateChanged(state);
        return Results.Ok(CommandResult.Ok(request.ResolveCommandId(), ActionType.SetModes, "Modes updated"));
    }

    var result = await dispatcher.DispatchAsync(request, ct);
    return Results.Ok(result);
});

app.MapHub<DeckHub>(DeckHubContract.HubRoute);

app.Run();

public partial class Program { }
