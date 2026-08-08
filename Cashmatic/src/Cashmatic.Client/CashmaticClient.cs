using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Cashmatic.Client;

/// <summary>
/// Cashmatic nakit geri dönüşüm cihazlarıyla konuşan istemci.
///
/// Protokol (Odoo pos_cashmatic modülü + marelsrl/cashmatic-api referansından):
///  - Cihaza doğrudan REST/JSON: https://IP:50301 (veya http://IP:80)
///  - Tüm çağrılar POST, gövde JSON; yanıt zarfı {"code":0,"message":...,"data":{...}}
///    (code != 0 → hata)
///  - Kimlik: POST /api/user/Login {username,password} → Bearer token;
///    /api/user/RenewToken ile tazelenir. 401/403 → yeniden login.
///  - Ödeme: /api/transaction/StartPayment {amount(kuruş), reference} →
///    /api/device/ActiveTransaction ile polling (operation "idle" olana kadar;
///    inserted/dispensed anlık) → /api/device/LastTransaction → notDispensed.
///  - İptal: /api/transaction/CancelPayment; para çekme: StartWithdrawal.
/// </summary>
public sealed class CashmaticClient : IDisposable
{
    internal static class Endpoints
    {
        public const string Login = "/api/user/Login";
        public const string RenewToken = "/api/user/RenewToken";
        public const string StartPayment = "/api/transaction/StartPayment";
        public const string CancelPayment = "/api/transaction/CancelPayment";
        public const string StartWithdrawal = "/api/transaction/StartWithdrawal";
        public const string ActiveTransaction = "/api/device/ActiveTransaction";
        public const string LastTransaction = "/api/device/LastTransaction";
        public const string DeviceInfo = "/api/device/GetDeviceInfo";
        public const string AllLevels = "/api/device/AllLevels";
    }

    private readonly CashmaticClientOptions _options;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly Uri _baseAddress;
    private string? _token;

    /// <summary>Polling sırasında anlık durum (atılan/verilen tutar) bildirimi.</summary>
    public event Action<CashmaticTransactionStatus>? OnTransactionProgress;

    public CashmaticClient(CashmaticClientOptions options, HttpClient? httpClient = null)
    {
        _options = options;
        var scheme = options.UseHttps ? "https" : "http";
        var port = options.Port ?? (options.UseHttps ? 50301 : 80);
        _baseAddress = new Uri($"{scheme}://{options.Host}:{port}");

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

    /// <summary>Para birimi tutarını cihazın beklediği tam sayı kuruş değerine çevirir.</summary>
    public static long ToDeviceAmount(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Tam ödeme akışı: token → StartPayment → idle olana kadar polling →
    /// LastTransaction. İptal edilirse (ct) CancelPayment gönderilir ve cihazın
    /// parayı iade etmesi beklenir.
    /// </summary>
    public Task<CashmaticPaymentResult> PayAsync(
        decimal amount, string reference, CancellationToken ct = default) =>
        RunTransactionAsync(Endpoints.StartPayment, amount, reference, ct);

    /// <summary>Kasadan para çekme akışı (ör. iade): StartWithdrawal + aynı polling.</summary>
    public Task<CashmaticPaymentResult> WithdrawAsync(
        decimal amount, string reference, CancellationToken ct = default) =>
        RunTransactionAsync(Endpoints.StartWithdrawal, amount, reference, ct);

    private async Task<CashmaticPaymentResult> RunTransactionAsync(
        string endpoint, decimal amount, string reference, CancellationToken ct)
    {
        await RenewOrLoginAsync(ct);
        await SendAsync(endpoint, new { amount = ToDeviceAmount(amount), reference }, ct);

        var cancelled = false;
        try
        {
            await PollUntilIdleAsync(ct);
        }
        catch (OperationCanceledException)
        {
            // Kasiyer iptali: cihaza iptal gönder, iade bitene kadar beklemeye devam et
            cancelled = true;
            await SendAsync(Endpoints.CancelPayment, new { }, CancellationToken.None);
            await PollUntilIdleAsync(CancellationToken.None);
        }

        var last = await SendAsync(Endpoints.LastTransaction, new { }, CancellationToken.None);
        return new CashmaticPaymentResult
        {
            RequestedAmount = amount,
            Inserted = GetLong(last, "inserted") / 100m,
            Dispensed = GetLong(last, "dispensed") / 100m,
            NotDispensed = GetLong(last, "notDispensed") / 100m,
            Cancelled = cancelled,
        };
    }

    /// <summary>Devam eden işlemi iptal eder (PayAsync dışından çağrılabilir).</summary>
    public async Task CancelCurrentPaymentAsync(CancellationToken ct = default)
    {
        await RenewOrLoginAsync(ct);
        await SendAsync(Endpoints.CancelPayment, new { }, ct);
    }

    /// <summary>Devam eden işlemin anlık durumunu sorgular.</summary>
    public async Task<CashmaticTransactionStatus> GetActiveTransactionAsync(CancellationToken ct = default)
    {
        var data = await SendAsync(Endpoints.ActiveTransaction, new { }, ct);
        return new CashmaticTransactionStatus
        {
            Operation = data.TryGetProperty("operation", out var op)
                ? op.GetString() ?? "idle"
                : "idle",
            Inserted = GetLong(data, "inserted"),
            Dispensed = GetLong(data, "dispensed"),
        };
    }

    /// <summary>Cihaz bilgisi (model, seri no vb.) — ham JSON döner.</summary>
    public async Task<JsonElement> GetDeviceInfoAsync(CancellationToken ct = default)
    {
        await RenewOrLoginAsync(ct);
        return await SendAsync(Endpoints.DeviceInfo, new { }, ct);
    }

    /// <summary>Kasadaki kupür seviyeleri — ham JSON döner (model/firmware'e göre değişir).</summary>
    public async Task<JsonElement> GetAllLevelsAsync(CancellationToken ct = default)
    {
        await RenewOrLoginAsync(ct);
        return await SendAsync(Endpoints.AllLevels, new { }, ct);
    }

    private async Task PollUntilIdleAsync(CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            CashmaticTransactionStatus status;
            try
            {
                status = await GetActiveTransactionAsync(ct);
            }
            catch (CashmaticException e) when (e.IsAuthError)
            {
                // Token polling sırasında düştü: tazele ve devam et (Odoo davranışı)
                await RenewOrLoginAsync(ct);
                continue;
            }

            if (status.IsIdle)
                return;

            OnTransactionProgress?.Invoke(status);
            await Task.Delay(_options.PollInterval, ct);
        }
    }

    /// <summary>Önce RenewToken dener; başarısızsa Login ile yeni token alır.</summary>
    internal async Task RenewOrLoginAsync(CancellationToken ct)
    {
        if (_token is not null)
        {
            try
            {
                var renewed = await SendAsync(Endpoints.RenewToken, new { }, ct);
                if (renewed.TryGetProperty("token", out var renewedToken) &&
                    renewedToken.GetString() is { Length: > 0 } newToken)
                {
                    _token = newToken;
                    return;
                }
            }
            catch (CashmaticException)
            {
                // Renew başarısız → tam login'e düş
            }
        }

        _token = null;
        var login = await SendAsync(Endpoints.Login,
            new { username = _options.Username, password = _options.Password }, ct);
        _token = login.TryGetProperty("token", out var token) ? token.GetString() : null;
        if (string.IsNullOrEmpty(_token))
            throw new CashmaticException("Login yanıtında token yok.");
    }

    /// <summary>POST çağrısı yapar, {code,message,data} zarfını açar, data'yı döner.</summary>
    internal async Task<JsonElement> SendAsync(string path, object payload, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_baseAddress, path))
        {
            Content = JsonContent.Create(payload),
        };
        if (_token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CashmaticException("Cashmatic cihazına ulaşılamıyor (zaman aşımı).");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new CashmaticException(
                    $"Cashmatic HTTP {(int)response.StatusCode} döndürdü.",
                    httpStatus: (int)response.StatusCode);

            var body = await response.Content.ReadAsStringAsync(ct);
            return ParseEnvelope(body);
        }
    }

    /// <summary>{"code":0,"message":...,"data":{...}} zarfını doğrular ve data'yı çıkarır.</summary>
    internal static JsonElement ParseEnvelope(string body)
    {
        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(body);
            root = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new CashmaticException("Cashmatic yanıtı JSON olarak çözümlenemedi.");
        }

        var code = root.TryGetProperty("code", out var codeElement) &&
                   codeElement.TryGetInt32(out var parsed)
            ? parsed
            : -1;
        if (code != 0)
        {
            var message = root.TryGetProperty("message", out var msg)
                ? msg.GetString()
                : null;
            throw new CashmaticException(
                message ?? $"Cashmatic hata kodu {code} döndürdü.", apiCode: code);
        }

        return root.TryGetProperty("data", out var data) ? data : default;
    }

    private static long GetLong(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var v))
            return 0;
        return v.ValueKind switch
        {
            JsonValueKind.Number => v.GetInt64(),
            JsonValueKind.String when long.TryParse(v.GetString(), out var l) => l,
            _ => 0,
        };
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
            _http.Dispose();
    }
}
