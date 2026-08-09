using System.Globalization;
using System.Text.Json;

namespace CashDro.Client;

/// <summary>
/// Azkoyen CashDro cihazına Cashdro3WS web servisi üzerinden konuşan istemci.
///
/// Protokol özeti (OCA pos_cashdro modülünden tersine mühendislikle çıkarıldı):
/// tüm çağrılar HTTPS GET, parametreler query string'de taşınır:
///   https://IP/Cashdro3WS/index.php?name=USER&amp;password=PASS&amp;operation=OP&amp;...
///
/// Satış akışı:
///   1. startOperation (type=4, parameters={"amount":KURUS}) → operationId
///   2. acknowledgeOperationId (operationId)
///   3. askOperation (operationId) → state "F" olana kadar polling; totalin döner
///   4. finishOperation (type=2, operationId) → iptal/sonlandırma
/// </summary>
public sealed class CashdroClient : IDisposable
{
    private readonly CashdroClientOptions _options;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    public CashdroClient(CashdroClientOptions options, HttpClient? httpClient = null)
    {
        _options = options;
        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            var handler = new HttpClientHandler();
            if (options.AllowSelfSignedCertificates)
                handler.ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
            _http = new HttpClient(handler) { Timeout = options.RequestTimeout };
            _ownsHttpClient = true;
        }
    }

    /// <summary>Para birimi tutarını cihazın beklediği tam sayı kuruş/cent değerine çevirir (12.50 → 1250).</summary>
    public static long ToDeviceAmount(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    /// <summary>Satış operasyonu başlatır ve cihazın verdiği operationId'yi döner.</summary>
    public async Task<string> StartSaleAsync(decimal amount, CancellationToken ct = default)
    {
        var parametersJson = JsonSerializer.Serialize(new { amount = ToDeviceAmount(amount) });
        var url = BuildUrl("startOperation", new Dictionary<string, string>
        {
            ["type"] = ((int)CashdroOperationType.Sale).ToString(CultureInfo.InvariantCulture),
            ["posid"] = $"pos-{_options.PosId}",
            ["posuser"] = _options.PosUser,
            ["parameters"] = parametersJson,
        });

        var body = await GetAsync(url, ct);
        var operationId = ExtractOperationId(body)
            ?? throw new CashdroException("startOperation yanıtından operationId çıkarılamadı.", body);
        return operationId;
    }

    /// <summary>Operasyonu cihaza onaylar (acknowledgeOperationId).</summary>
    public async Task AcknowledgeOperationAsync(string operationId, CancellationToken ct = default)
    {
        var url = BuildUrl("acknowledgeOperationId", new() { ["operationId"] = operationId });
        await GetAsync(url, ct);
    }

    /// <summary>Operasyon durumunu sorgular (askOperation).</summary>
    public async Task<CashdroOperationStatus> AskOperationAsync(string operationId, CancellationToken ct = default)
    {
        var url = BuildUrl("askOperation", new() { ["operationId"] = operationId });
        var body = await GetAsync(url, ct);
        return ParseStatus(body);
    }

    /// <summary>Operasyonu sonlandırır/iptal eder (finishOperation, type=2).</summary>
    public async Task FinishOperationAsync(string operationId, int type = 2, CancellationToken ct = default)
    {
        var url = BuildUrl("finishOperation", new()
        {
            ["type"] = type.ToString(CultureInfo.InvariantCulture),
            ["operationId"] = operationId,
        });
        await GetAsync(url, ct);
    }

    /// <summary>
    /// Tam satış akışını yürütür: başlat → onayla → state "F" olana kadar sorgula.
    /// İptal edilirse (ct) cihaza finishOperation gönderilir.
    /// </summary>
    public async Task<CashdroSaleResult> ExecuteSaleAsync(
        decimal amount,
        IProgress<CashdroOperationStatus>? progress = null,
        CancellationToken ct = default)
    {
        var operationId = await StartSaleAsync(amount, ct);
        await AcknowledgeOperationAsync(operationId, ct);

        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var status = await AskOperationAsync(operationId, ct);
                progress?.Report(status);

                if (status.IsFinished)
                {
                    return new CashdroSaleResult
                    {
                        OperationId = operationId,
                        Completed = true,
                        RequestedAmount = amount,
                        TotalInserted = status.TotalIn / 100m,
                        ChangeGiven = status.TotalOut / 100m,
                    };
                }

                await Task.Delay(_options.PollInterval, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Kasiyer/POS iptali: cihazdaki operasyonu da kapat, para müşteriye iade edilir.
            await FinishOperationAsync(operationId, ct: CancellationToken.None);
            return new CashdroSaleResult
            {
                OperationId = operationId,
                Completed = false,
                RequestedAmount = amount,
            };
        }
    }

    internal Uri BuildUrl(string operation, Dictionary<string, string> extra)
    {
        var query = new List<KeyValuePair<string, string>>
        {
            new("name", _options.UserName),
            new("password", _options.Password),
            new("operation", operation),
        };
        query.AddRange(extra);

        var qs = string.Join("&", query.Select(kv =>
            $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return new Uri(_options.BaseAddress, $"/Cashdro3WS/index.php?{qs}");
    }

    private async Task<string> GetAsync(Uri url, CancellationToken ct)
    {
        using var response = await _http.GetAsync(url, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new CashdroException($"CashDro HTTP {(int)response.StatusCode} döndürdü.", body);
        return body;
    }

    /// <summary>
    /// startOperation yanıtından operationId çıkarır. Firmware sürümleri arasında
    /// yanıt biçimi değişebildiği için toleranslı davranır: JSON içinde
    /// operationId / data alanını arar; JSON değilse gövdeyi ID olarak kabul eder.
    /// </summary>
    internal static string? ExtractOperationId(string body)
    {
        body = body.Trim();
        if (body.Length == 0) return null;

        if (TryParseJson(body, out var root))
        {
            var data = Unwrap(root);
            if (data.ValueKind == JsonValueKind.Object)
            {
                if (data.TryGetProperty("operationId", out var opId))
                    return opId.ToString();
                if (data.TryGetProperty("operation", out var op) &&
                    op.ValueKind == JsonValueKind.Object &&
                    op.TryGetProperty("operationId", out var nested))
                    return nested.ToString();
            }
            else if (data.ValueKind is JsonValueKind.String or JsonValueKind.Number)
            {
                var s = data.ToString();
                return s.Length > 0 ? s : null;
            }
            return null;
        }

        // JSON değil: gövde doğrudan ID olabilir.
        return body;
    }

    internal static CashdroOperationStatus ParseStatus(string body)
    {
        if (!TryParseJson(body, out var root))
            throw new CashdroException("askOperation yanıtı JSON olarak çözümlenemedi.", body);

        var data = Unwrap(root);
        if (data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty("operation", out var op) &&
            op.ValueKind == JsonValueKind.Object)
        {
            return new CashdroOperationStatus
            {
                State = GetString(op, "state") ?? "",
                TotalIn = GetLong(op, "totalin"),
                TotalOut = GetLong(op, "totalout"),
                RawJson = body,
            };
        }

        throw new CashdroException("askOperation yanıtında operation nesnesi bulunamadı.", body);
    }

    /// <summary>response → data zincirini açar; data string-encoded JSON ise onu da çözer.</summary>
    private static JsonElement Unwrap(JsonElement root)
    {
        var current = root;
        if (current.ValueKind == JsonValueKind.Object &&
            current.TryGetProperty("response", out var resp))
            current = resp;
        if (current.ValueKind == JsonValueKind.Object &&
            current.TryGetProperty("data", out var data))
            current = data;
        if (current.ValueKind == JsonValueKind.String &&
            TryParseJson(current.GetString() ?? "", out var inner))
            current = inner;
        return current;
    }

    private static bool TryParseJson(string text, out JsonElement element)
    {
        element = default;
        text = text.Trim();
        if (!text.StartsWith('{') && !text.StartsWith('[') && !text.StartsWith('"'))
            return false;
        try
        {
            using var doc = JsonDocument.Parse(text);
            element = doc.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? GetString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) ? v.ToString() : null;

    private static long GetLong(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var v)) return 0;
        return v.ValueKind switch
        {
            JsonValueKind.Number => v.GetInt64(),
            JsonValueKind.String when long.TryParse(v.GetString(), out var l) => l,
            _ => 0,
        };
    }

    public void Dispose()
    {
        if (_ownsHttpClient) _http.Dispose();
    }
}
