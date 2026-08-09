using System.Text.Json;
using PosSim.Core;

namespace PosSim.Device.Protocols;

/// <summary>
/// CashDro (Cashdro3WS) ve Cashmatic (REST/JSON) protokollerinin cihaz tarafı.
/// İkisi de HTTP olduğu için aynı Kestrel portunu paylaşır; yollar çakışmaz.
/// </summary>
public static class HttpProtocols
{
    // Oturum düşmesi senaryosunda bir kez 401 döndürmek için bayrak.
    private static readonly HashSet<DeviceKind> PendingAuthDrop = [];

    public static void MapCashDro(WebApplication app, SimulatorHub hub)
    {
        // Cashdro3WS: tüm çağrılar HTTP GET, parametreler query string'de.
        app.MapGet("/Cashdro3WS/index.php", (HttpRequest request) =>
        {
            var session = hub.Session(DeviceKind.CashDro);
            var query = request.Query;
            var operation = query["operation"].ToString();

            if (string.IsNullOrEmpty(query["name"]) || string.IsNullOrEmpty(query["password"]))
                return Results.Json(new { response = new { code = 0, error = "auth" } });

            session.PosConnected = true;
            session.Write("POS→CİHAZ", $"GET operation={operation}"
                + (query.ContainsKey("operationId") ? $"&operationId={query["operationId"]}" : ""));

            switch (operation)
            {
                case "startOperation":
                {
                    var parameters = JsonSerializer.Deserialize<JsonElement>(query["parameters"].ToString());
                    var amount = parameters.GetProperty("amount").GetInt64();
                    var operationId = Random.Shared.Next(1000, 9999).ToString();
                    _ = session.StartPaymentAsync(amount, operationId);
                    session.Write("CİHAZ→POS", $"operationId={operationId}");
                    return Results.Json(new
                    {
                        response = new { code = 1, data = new { operationId } },
                    });
                }

                case "acknowledgeOperationId":
                    session.Write("CİHAZ→POS", "ack");
                    return Results.Json(new { response = new { code = 1, data = "ack" } });

                case "askOperation":
                {
                    // "F" = Finished. POS bu harfi görene kadar yoklamaya devam eder.
                    var finished = session.State is SessionState.Completed
                        or SessionState.Cancelled or SessionState.Error or SessionState.Idle;
                    var state = finished ? "F" : "E";
                    var totalIn = session.State == SessionState.Completed ? session.Inserted : 0;
                    var totalOut = session.State == SessionState.Completed ? session.Change.Dispensed : 0;

                    // Yoklama yanıtında anlık atılan tutar da taşınır; POS ekranı
                    // ilerlemeyi buradan öğrenir.
                    if (!finished)
                        totalIn = session.Inserted;

                    session.Write("CİHAZ→POS", $"state={state} totalin={totalIn} totalout={totalOut}");
                    return Results.Json(new
                    {
                        response = new
                        {
                            code = 1,
                            data = new
                            {
                                operation = new
                                {
                                    operationId = query["operationId"].ToString(),
                                    state,
                                    totalin = totalIn,
                                    totalout = totalOut,
                                },
                            },
                        },
                    });
                }

                case "finishOperation":
                    session.RequestCancel();
                    session.Write("CİHAZ→POS", "finished");
                    return Results.Json(new { response = new { code = 1, data = "finished" } });

                default:
                    return Results.Json(new
                    {
                        response = new { code = 0, error = $"unknown operation '{operation}'" },
                    });
            }
        });
    }

    public static void MapCashmatic(WebApplication app, SimulatorHub hub)
    {
        var session = hub.Session(DeviceKind.Cashmatic);
        var tokens = new HashSet<string>();

        static IResult Ok(object? data = null) =>
            Results.Json(new { code = 0, message = "", data });

        bool Authorized(HttpRequest request) =>
            request.Headers.Authorization.ToString() is { } auth
            && auth.StartsWith("Bearer ")
            && tokens.Contains(auth["Bearer ".Length..]);

        string IssueToken()
        {
            var token = $"tok-{Guid.NewGuid():N}";
            tokens.Add(token);
            return token;
        }

        app.MapPost("/api/user/Login", async (HttpRequest request) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
            var username = body.GetProperty("username").GetString();
            session.PosConnected = true;
            session.Write("POS→CİHAZ", $"POST /api/user/Login ({username})");
            var token = IssueToken();
            session.Write("CİHAZ→POS", "token verildi");
            return Ok(new { token, username });
        });

        app.MapPost("/api/user/RenewToken", (HttpRequest request) =>
        {
            session.Write("POS→CİHAZ", "POST /api/user/RenewToken");
            if (!Authorized(request))
            {
                session.Write("CİHAZ→POS", "401 — token geçersiz");
                return Results.Unauthorized();
            }
            return Ok(new { token = IssueToken() });
        });

        app.MapPost("/api/transaction/StartPayment", async (HttpRequest request) =>
        {
            if (!Authorized(request))
                return Results.Unauthorized();
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
            var amount = body.GetProperty("amount").GetInt64();
            var reference = body.TryGetProperty("reference", out var r) ? r.GetString() : null;
            session.Write("POS→CİHAZ", $"POST StartPayment amount={amount} reference={reference}");

            if (session.Faults.SessionDrop)
                PendingAuthDrop.Add(DeviceKind.Cashmatic);

            _ = session.StartPaymentAsync(amount, reference ?? "-");
            return Ok();
        });

        app.MapPost("/api/transaction/StartWithdrawal", async (HttpRequest request) =>
        {
            if (!Authorized(request))
                return Results.Unauthorized();
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
            var amount = body.GetProperty("amount").GetInt64();
            session.Write("POS→CİHAZ", $"POST StartWithdrawal amount={amount}");
            _ = session.StartPaymentAsync(amount, "withdrawal");
            return Ok();
        });

        app.MapPost("/api/transaction/CancelPayment", (HttpRequest request) =>
        {
            if (!Authorized(request))
                return Results.Unauthorized();
            session.Write("POS→CİHAZ", "POST CancelPayment");
            session.RequestCancel();
            return Ok();
        });

        app.MapPost("/api/device/ActiveTransaction", (HttpRequest request) =>
        {
            if (!Authorized(request))
                return Results.Unauthorized();

            // Arıza senaryosu: token bir kez düşer, POS yeniden giriş yapıp devam eder.
            if (PendingAuthDrop.Remove(DeviceKind.Cashmatic))
            {
                session.Write("CİHAZ→POS", "401 — oturum düştü (arıza senaryosu)");
                return Results.Unauthorized();
            }

            var busy = session.State is SessionState.WaitingPayment or SessionState.NoteRejected
                or SessionState.Counting or SessionState.Dispensing or SessionState.Refunding;
            var operation = busy ? "payment" : "idle";
            return Ok(new
            {
                operation,
                inserted = session.Inserted,
                dispensed = busy ? 0 : session.Change.Dispensed,
            });
        });

        app.MapPost("/api/device/LastTransaction", (HttpRequest request) =>
        {
            if (!Authorized(request))
                return Results.Unauthorized();
            session.Write("CİHAZ→POS", $"LastTransaction notDispensed={session.Change.NotDispensed}");
            return Ok(new
            {
                inserted = session.State == SessionState.Completed ? session.Inserted : 0,
                dispensed = session.Change.Dispensed,
                notDispensed = session.Change.NotDispensed,
            });
        });

        app.MapPost("/api/device/GetDeviceInfo", (HttpRequest request) =>
            !Authorized(request)
                ? Results.Unauthorized()
                : Ok(new { model = "Cashmatic Simulator", serial = "CM-SIM-0001", firmware = "1.0.0" }));

        app.MapPost("/api/device/AllLevels", (HttpRequest request) =>
            !Authorized(request)
                ? Results.Unauthorized()
                : Ok(new
                {
                    levels = Euro.All
                        .Select(v => new { value = v, pieces = session.Inventory.PiecesOf(v) })
                        .ToArray(),
                }));
    }
}
