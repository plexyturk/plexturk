using System.Collections.Concurrent;
using System.Text.Json;

// Gerçek cihaz olmadan geliştirme yapabilmek için Cashdro3WS'yi taklit eden
// mock sunucu. Satış başlatıldıktan sonra müşterinin ~3 saniyede parayı
// attığını simüle eder ve para üstünü hesaplar.
//
// Çalıştırma: dotnet run --project src/CashDro.MockServer  (http://localhost:5100)

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("CASHDRO_MOCK_URL") ?? "http://localhost:5100");
var app = builder.Build();

var operations = new ConcurrentDictionary<string, MockOperation>();
var nextId = 1000;

app.MapGet("/Cashdro3WS/index.php", (HttpRequest req) =>
{
    var q = req.Query;
    string operation = q["operation"].ToString();

    // Gerçek cihazdaki gibi name/password bekle.
    if (string.IsNullOrEmpty(q["name"]) || string.IsNullOrEmpty(q["password"]))
        return Results.Json(new { response = new { code = 0, error = "auth" } });

    switch (operation)
    {
        case "startOperation":
        {
            var parameters = JsonSerializer.Deserialize<JsonElement>(q["parameters"].ToString());
            long amount = parameters.GetProperty("amount").GetInt64();
            var id = Interlocked.Increment(ref nextId).ToString();
            operations[id] = new MockOperation(id, amount, DateTime.UtcNow);
            app.Logger.LogInformation("startOperation: id={Id} amount={Amount} posid={PosId}",
                id, amount, q["posid"].ToString());
            return Results.Json(new { response = new { code = 1, data = new { operationId = id } } });
        }
        case "acknowledgeOperationId":
        {
            var id = q["operationId"].ToString();
            if (operations.TryGetValue(id, out var op)) op.Acknowledged = true;
            return Results.Json(new { response = new { code = 1, data = "ack" } });
        }
        case "askOperation":
        {
            var id = q["operationId"].ToString();
            if (!operations.TryGetValue(id, out var op))
                return Results.Json(new { response = new { code = 0, error = "unknown operation" } });

            // 3 saniye sonra müşteri tam tutarın üstünde para atmış olsun:
            // istenen tutarı bir üst 5 birime (500 kuruş) yuvarlayıp para üstü çıkart.
            bool finished = op.Cancelled ||
                            (op.Acknowledged && DateTime.UtcNow - op.StartedAt > TimeSpan.FromSeconds(3));
            long totalIn = 0, totalOut = 0;
            string state = "P"; // in progress
            if (finished && !op.Cancelled)
            {
                totalIn = (op.Amount + 499) / 500 * 500;
                totalOut = totalIn - op.Amount;
                state = "F";
            }
            else if (op.Cancelled)
            {
                state = "F";
            }

            return Results.Json(new
            {
                response = new
                {
                    code = 1,
                    data = new { operation = new { operationId = id, state, totalin = totalIn, totalout = totalOut } }
                }
            });
        }
        case "finishOperation":
        {
            var id = q["operationId"].ToString();
            if (operations.TryGetValue(id, out var op)) op.Cancelled = true;
            return Results.Json(new { response = new { code = 1, data = "finished" } });
        }
        default:
            return Results.Json(new { response = new { code = 0, error = $"unknown operation '{operation}'" } });
    }
});

app.Run();

sealed class MockOperation(string id, long amount, DateTime startedAt)
{
    public string Id { get; } = id;
    public long Amount { get; } = amount;
    public DateTime StartedAt { get; } = startedAt;
    public bool Acknowledged { get; set; }
    public bool Cancelled { get; set; }
}
