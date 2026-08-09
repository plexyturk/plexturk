using System.Text;
using PosSim.Core;
using PosSim.Demo;

// POS demo uygulaması: cihaz seçilir, tutar gönderilir, sonuç anlık izlenir.
// Ödemeyi daha önce yazdığımız gerçek istemci kütüphaneleri yürütür.
//
//   http://localhost:5600     POS ekranı
//
// Çalıştırma: dotnet run --project src/PosSim.Demo

var builder = WebApplication.CreateBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

var port = int.TryParse(Environment.GetEnvironmentVariable("POSSIM_DEMO_PORT"), out var p) ? p : 5600;
var deviceHost = Environment.GetEnvironmentVariable("POSSIM_DEVICE_HOST") ?? "localhost";
var devicePort = int.TryParse(Environment.GetEnvironmentVariable("POSSIM_DEVICE_PORT"), out var d) ? d : 5601;
var cashlogyPort = int.TryParse(Environment.GetEnvironmentVariable("POSSIM_CASHLOGY_PORT"), out var c) ? c : 5602;

var hub = new DemoHub();
var runner = new PosRunner(hub);
builder.Services.AddSingleton(hub);
builder.Services.AddSingleton(runner);
builder.WebHost.UseUrls($"http://localhost:{port}");

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

// Cihaz listesi — POS ekranındaki seçim kutusunu besler.
app.MapGet("/devices", () => Results.Json(DeviceCatalog.All.Select(info => new
{
    kind = info.Kind.ToString(),
    name = info.Name,
    vendor = info.Vendor,
    transport = info.Transport,
    statusStyle = info.StatusStyle,
    accent = info.Accent,
})));

app.MapPost("/pay", (PayRequest request) =>
{
    if (runner.IsBusy)
        return Results.Conflict(new { error = "Devam eden bir işlem var." });
    if (request.Amount <= 0)
        return Results.BadRequest(new { error = "Tutar sıfırdan büyük olmalı." });

    var device = DeviceCatalog.Parse(request.Device);
    _ = runner.RunAsync(device, request.Amount, deviceHost, devicePort, cashlogyPort);
    return Results.Ok();
});

app.MapPost("/cancel", () =>
{
    runner.Cancel();
    hub.Log(runner.Current?.Device ?? DeviceKind.CashDro, "Kasiyer iptal etti");
    return Results.Ok();
});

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

app.Run();

internal sealed record PayRequest(string Device, decimal Amount);
