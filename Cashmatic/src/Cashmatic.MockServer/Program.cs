using System.Collections.Concurrent;
using System.Text.Json;

// Gerçek cihaz olmadan geliştirme için Cashmatic REST API'sini taklit eden mock.
// StartPayment sonrası müşterinin ~3 saniyede parayı attığını simüle eder;
// ActiveTransaction polling'i inserted/dispensed değerlerini canlı gösterir.
//
// Çalıştırma: dotnet run --project src/Cashmatic.MockServer  (http://localhost:5300)
// Kullanıcı: demo / demo

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("CASHMATIC_MOCK_URL") ?? "http://localhost:5300");
var app = builder.Build();

var tokens = new ConcurrentDictionary<string, DateTime>();
var device = new MockDeviceState();

static IResult Ok(object? data = null) => Results.Json(new { code = 0, message = "", data });
static IResult Error(int code, string message) => Results.Json(new { code, message });

bool IsAuthorized(HttpRequest request) =>
    request.Headers.Authorization.ToString() is var auth &&
    auth.StartsWith("Bearer ") &&
    tokens.ContainsKey(auth["Bearer ".Length..]);

string IssueToken()
{
    var token = $"tok-{Guid.NewGuid():N}";
    tokens[token] = DateTime.UtcNow;
    return token;
}

app.MapPost("/api/user/Login", async (HttpRequest request) =>
{
    var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
    var username = body.GetProperty("username").GetString();
    var password = body.GetProperty("password").GetString();
    var expectedUser = Environment.GetEnvironmentVariable("CASHMATIC_USER") ?? "demo";
    var expectedPass = Environment.GetEnvironmentVariable("CASHMATIC_PASSWORD") ?? "demo";
    if (username != expectedUser || password != expectedPass)
        return Error(102, "invalid credentials");
    app.Logger.LogInformation("mock: login ok ({User})", username);
    return Ok(new { token = IssueToken(), username });
});

app.MapPost("/api/user/RenewToken", (HttpRequest request) =>
    !IsAuthorized(request)
        ? Results.Unauthorized()
        : Ok(new { token = IssueToken() }));

app.MapPost("/api/transaction/StartPayment", async (HttpRequest request) =>
{
    if (!IsAuthorized(request))
        return Results.Unauthorized();
    var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
    var amount = body.GetProperty("amount").GetInt64();
    var reference = body.TryGetProperty("reference", out var r) ? r.GetString() : null;
    if (!device.TryStart("payment", amount, reference))
        return Error(201, "transaction already in progress");
    app.Logger.LogInformation("mock: StartPayment amount={Amount} ref={Ref}", amount, reference);
    _ = Task.Run(() => device.SimulatePaymentAsync());
    return Ok();
});

app.MapPost("/api/transaction/StartWithdrawal", async (HttpRequest request) =>
{
    if (!IsAuthorized(request))
        return Results.Unauthorized();
    var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
    var amount = body.GetProperty("amount").GetInt64();
    var reference = body.TryGetProperty("reference", out var r) ? r.GetString() : null;
    if (!device.TryStart("withdrawal", amount, reference))
        return Error(201, "transaction already in progress");
    app.Logger.LogInformation("mock: StartWithdrawal amount={Amount}", amount);
    _ = Task.Run(() => device.SimulateWithdrawalAsync());
    return Ok();
});

app.MapPost("/api/transaction/CancelPayment", (HttpRequest request) =>
{
    if (!IsAuthorized(request))
        return Results.Unauthorized();
    app.Logger.LogInformation("mock: CancelPayment");
    device.Cancel();
    return Ok();
});

app.MapPost("/api/device/ActiveTransaction", (HttpRequest request) =>
    !IsAuthorized(request)
        ? Results.Unauthorized()
        : Ok(device.ActiveSnapshot()));

app.MapPost("/api/device/LastTransaction", (HttpRequest request) =>
    !IsAuthorized(request)
        ? Results.Unauthorized()
        : Ok(device.LastSnapshot()));

app.MapPost("/api/device/GetDeviceInfo", (HttpRequest request) =>
    !IsAuthorized(request)
        ? Results.Unauthorized()
        : Ok(new { model = "CashmaticMock", serial = "CM-MOCK-0001", firmware = "1.0.0" }));

app.MapPost("/api/device/AllLevels", (HttpRequest request) =>
    !IsAuthorized(request)
        ? Results.Unauthorized()
        : Ok(new
        {
            levels = new object[]
            {
                new { value = 5000, pieces = 10 },
                new { value = 2000, pieces = 20 },
                new { value = 1000, pieces = 30 },
                new { value = 500, pieces = 40 },
                new { value = 100, pieces = 50 },
            },
        }));

app.Run();

/// <summary>Mock cihazın işlem durumu; tek işlem aynı anda yürür.</summary>
sealed class MockDeviceState
{
    private readonly object _lock = new();
    private string _operation = "idle";
    private long _amount;
    private long _inserted;
    private long _dispensed;
    private string? _reference;
    private bool _cancelRequested;
    private (long Inserted, long Dispensed, long NotDispensed, string? Reference) _last;

    public bool TryStart(string operation, long amount, string? reference)
    {
        lock (_lock)
        {
            if (_operation != "idle")
                return false;
            _operation = operation;
            _amount = amount;
            _inserted = 0;
            _dispensed = 0;
            _reference = reference;
            _cancelRequested = false;
            return true;
        }
    }

    public void Cancel()
    {
        lock (_lock)
        {
            _cancelRequested = true;
        }
    }

    public object ActiveSnapshot()
    {
        lock (_lock)
        {
            return new { operation = _operation, inserted = _inserted, dispensed = _dispensed };
        }
    }

    public object LastSnapshot()
    {
        lock (_lock)
        {
            return new
            {
                inserted = _last.Inserted,
                dispensed = _last.Dispensed,
                notDispensed = _last.NotDispensed,
                reference = _last.Reference,
            };
        }
    }

    /// <summary>Müşteri parayı ~6 adımda atar; iptal gelirse atılan iade edilir.</summary>
    public async Task SimulatePaymentAsync()
    {
        // Müşteri tutarı bir üst 500'lük dilime yuvarlayarak para atmış olsun
        var totalToInsert = (_amount + 499) / 500 * 500;
        for (var step = 1; step <= 6; step++)
        {
            await Task.Delay(500);
            lock (_lock)
            {
                if (_cancelRequested)
                {
                    // İade: o ana kadar atılan geri verilir
                    _dispensed = _inserted;
                    Finish(notDispensed: 0);
                    return;
                }
                _inserted = totalToInsert * step / 6;
            }
        }

        await Task.Delay(300);
        lock (_lock)
        {
            _dispensed = totalToInsert - _amount; // para üstü
            Finish(notDispensed: 0);
        }
    }

    public async Task SimulateWithdrawalAsync()
    {
        await Task.Delay(1000);
        lock (_lock)
        {
            _dispensed = _amount;
            Finish(notDispensed: 0);
        }
    }

    private void Finish(long notDispensed)
    {
        _last = (_inserted, _dispensed, notDispensed, _reference);
        _operation = "idle";
    }
}
