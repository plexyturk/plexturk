using System.Text;
using PosSim.Core;
using PosSim.Device;
using PosSim.Device.Protocols;

// Cihaz simülatörü: dört nakit cihazının protokol sunucusunu ve görsel
// arayüzünü birlikte barındırır.
//
//   http://localhost:5601        görsel simülatör + CashDro/Cashmatic/Glory protokolleri
//   tcp  localhost:5602          Cashlogy PayGate protokolü
//
// Çalıştırma: dotnet run --project src/PosSim.Device

var builder = WebApplication.CreateBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

var httpPort = int.TryParse(Environment.GetEnvironmentVariable("POSSIM_DEVICE_PORT"), out var p) ? p : 5601;
var tcpPort = int.TryParse(Environment.GetEnvironmentVariable("POSSIM_CASHLOGY_PORT"), out var t) ? t : 5602;

var hub = new SimulatorHub();
builder.Services.AddSingleton(hub);
builder.Services.AddHostedService(_ => new CashlogyProtocol(hub, tcpPort));
builder.WebHost.UseUrls($"http://localhost:{httpPort}");

var app = builder.Build();

app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();

// ---------------------------------------------------------------- protokoller
HttpProtocols.MapCashDro(app, hub);
HttpProtocols.MapCashmatic(app, hub);
GloryProtocol.Map(app, hub);

// ------------------------------------------------------- arayüz olay akışı (SSE)
app.MapGet("/events", async (HttpContext context) =>
{
    context.Response.Headers.ContentType = "text/event-stream";
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.Headers["X-Accel-Buffering"] = "no";

    var reader = hub.Subscribe(out var channel);
    try
    {
        foreach (var snapshot in hub.Snapshot())
            await WriteEventAsync(context, snapshot);

        await foreach (var payload in reader.ReadAllAsync(context.RequestAborted))
            await WriteEventAsync(context, payload);
    }
    catch (OperationCanceledException)
    {
    }
    finally
    {
        hub.Unsubscribe(channel);
    }
});

static async Task WriteEventAsync(HttpContext context, string payload)
{
    await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes($"data: {payload}\n\n"));
    await context.Response.Body.FlushAsync();
}

// ------------------------------------------------------------- arayüz komutları

DeviceSession Resolve(string device) => hub.Session(DeviceCatalog.Parse(device));

// Müşteri rolü: kupür atma.
app.MapPost("/ui/{device}/insert", (string device, long value) =>
{
    Resolve(device).Insert(value);
    return Results.Ok();
});

app.MapPost("/ui/{device}/cancel", (string device) =>
{
    Resolve(device).RequestCancel();
    return Results.Ok();
});

app.MapPost("/ui/{device}/jam", (string device) =>
{
    Resolve(device).TriggerJam();
    return Results.Ok();
});

app.MapPost("/ui/{device}/reset", (string device) =>
{
    Resolve(device).Reset();
    return Results.Ok();
});

app.MapPost("/ui/{device}/refill", (string device) =>
{
    Resolve(device).RefillInventory();
    return Results.Ok();
});

// Karar modu, tempo ve arıza senaryoları.
app.MapPost("/ui/{device}/settings", (string device, SettingsDto dto) =>
{
    var session = Resolve(device);
    if (dto.Mode is not null && Enum.TryParse<DecisionMode>(dto.Mode, out var mode))
        session.Mode = mode;
    if (dto.StepMs is { } stepMs)
        session.StepMs = Math.Clamp(stepMs, 50, 2000);
    if (dto.ChangeShortage is { } changeShortage)
        session.Faults.ChangeShortage = changeShortage;
    if (dto.RejectFirstNote is { } rejectFirstNote)
        session.Faults.RejectFirstNote = rejectFirstNote;
    if (dto.DeviceError is { } deviceError)
        session.Faults.DeviceError = deviceError;
    if (dto.SessionDrop is { } sessionDrop)
        session.Faults.SessionDrop = sessionDrop;

    // Ayar değişikliği arayüze hemen yansısın.
    session.Write("SİSTEM", "Ayarlar güncellendi");
    return Results.Ok();
});

app.Run();

internal sealed record SettingsDto(
    string? Mode,
    int? StepMs,
    bool? ChangeShortage,
    bool? RejectFirstNote,
    bool? DeviceError,
    bool? SessionDrop);
