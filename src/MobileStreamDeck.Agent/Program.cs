using MobileStreamDeck.Agent.Hubs;
using MobileStreamDeck.Agent.Security;
using MobileStreamDeck.Agent.Services;
using MobileStreamDeck.Agent.Services.Handlers;
using MobileStreamDeck.Contracts;

var isPublishedLayout = File.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot", "index.html"));
var builder = isPublishedLayout
    ? WebApplication.CreateBuilder(new WebApplicationOptions
    {
        Args = args,
        ContentRootPath = AppContext.BaseDirectory
    })
    : WebApplication.CreateBuilder(args);

var fileLoggingEnabled = !string.Equals(
    builder.Configuration["Logging:File:Enabled"],
    "false",
    StringComparison.OrdinalIgnoreCase);

if (fileLoggingEnabled)
{
    var logDirectory = builder.Configuration["Logging:File:Directory"] ??
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MobileStreamDeck",
            "logs");
    builder.Logging.AddProvider(new LocalFileLoggerProvider(logDirectory));
}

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
builder.Services.AddSingleton<IWindowProcessService, WindowsWindowProcessService>();
builder.Services.AddSingleton<WindowsAudioDeviceService>();
builder.Services.AddSingleton<IAudioDeviceService>(sp => sp.GetRequiredService<WindowsAudioDeviceService>());
builder.Services.AddSingleton<IAudioVolumeService>(sp => sp.GetRequiredService<WindowsAudioDeviceService>());

builder.Services.AddSingleton<ICommandHandler, MediaVolumeCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, SetVolumeCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, KeyComboCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, LaunchAppCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, SystemCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, SetModeCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, CleanCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, SwitchAudioCommandHandler>();
builder.Services.AddSingleton<ICommandHandler, FullResetCommandHandler>();

builder.Services.AddSingleton<CommandDispatcher>();
builder.Services.AddSingleton<CleanService>();
builder.Services.AddSingleton<AudioOutputService>();
builder.Services.AddSingleton<DeckProfileService>();
builder.Services.AddSingleton(_ => new DeckConfigurationService(
    builder.Configuration["DeckConfiguration:Path"] ??
    Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MobileStreamDeck",
        "deck-configuration.json")));

var app = builder.Build();

var deckConfiguration = app.Services.GetRequiredService<DeckConfigurationService>();
app.Logger.LogInformation(
    "Deck Configuration: {Path} — Pairing Token: {PairingToken}",
    deckConfiguration.FilePath,
    deckConfiguration.Current.PairingToken);

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseMiddleware<PairingTokenMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "MobileStreamDeck.Agent" }));

app.MapGet("/api/deck/state", (DeckProfileService profiles) =>
    Results.Ok(profiles.GetCurrentState()));

app.MapPost("/api/deck/mode", async (SetModeRequest request, DeckProfileService profiles, CancellationToken ct) =>
    await profiles.TrySetActiveModeAsync(request.ModeId, ct) is { } state
        ? Results.Ok(state)
        : Results.BadRequest(new { error = $"Unknown Mode '{request.ModeId}'." }));

app.MapGet("/api/deck/configuration", (DeckConfigurationService configuration) =>
    Results.Ok(configuration.Current));

app.MapPut("/api/deck/configuration", (DeckConfiguration update, DeckConfigurationService configuration) =>
    configuration.TryUpdate(update) is { } error
        ? Results.BadRequest(new { error })
        : Results.Ok(configuration.Current));

app.MapPost("/api/deck/clean", async (CommandDispatcher dispatcher, CancellationToken ct) =>
    Results.Ok(await dispatcher.DispatchAsync(new CommandRequest(ActionType.Clean), ct)));

app.MapPost("/api/deck/full-reset", (
    CommandDispatcher dispatcher,
    Microsoft.AspNetCore.SignalR.IHubContext<DeckHub, IDeckHubClient> hub,
    CancellationToken ct) =>
    DispatchHttpCommandAsync(new CommandRequest(ActionType.FullReset), dispatcher, hub, ct));

app.MapPost("/api/commands", (
    CommandRequest request,
    CommandDispatcher dispatcher,
    Microsoft.AspNetCore.SignalR.IHubContext<DeckHub, IDeckHubClient> hub,
    CancellationToken ct) =>
    DispatchHttpCommandAsync(request, dispatcher, hub, ct));

static async Task<IResult> DispatchHttpCommandAsync(
    CommandRequest request,
    CommandDispatcher dispatcher,
    Microsoft.AspNetCore.SignalR.IHubContext<DeckHub, IDeckHubClient> hub,
    CancellationToken ct)
{
    var result = await dispatcher.DispatchAsync(request, ct);
    if (result.Action == ActionType.FullReset)
    {
        await hub.Clients.All.CommandExecuted(result);
    }

    return Results.Ok(result);
}

app.MapHub<DeckHub>(DeckHubContract.HubRoute);

app.Run();

public partial class Program { }
