namespace Cashmatic.Client;

/// <summary>Cashmatic cihaz bağlantı ayarları.</summary>
public sealed class CashmaticClientOptions
{
    /// <summary>Cihazın IP adresi veya host adı.</summary>
    public required string Host { get; init; }

    /// <summary>
    /// Port. Boş bırakılırsa cihaz varsayılanı kullanılır:
    /// 50301 (HTTPS) / 80 (HTTP).
    /// </summary>
    public int? Port { get; init; }

    /// <summary>HTTPS kullan (cihazlar self-signed sertifikayla sunar).</summary>
    public bool UseHttps { get; init; } = true;

    /// <summary>API kullanıcı adı (Login isteğinde gönderilir).</summary>
    public required string Username { get; init; }

    /// <summary>API şifresi.</summary>
    public required string Password { get; init; }

    /// <summary>Self-signed sertifikaları kabul et (yalnızca yerel ağ için).</summary>
    public bool AllowSelfSignedCertificates { get; init; } = true;

    /// <summary>ActiveTransaction durum sorgulama aralığı.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Tek bir HTTP çağrısı için zaman aşımı (Odoo 5 sn kullanır).</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(5);
}

/// <summary>ActiveTransaction yanıtı — devam eden işlemin anlık durumu.</summary>
public sealed record CashmaticTransactionStatus
{
    /// <summary>"payment", "withdrawal", "refill", ... — "idle" = işlem yok/bitti.</summary>
    public required string Operation { get; init; }

    /// <summary>Müşterinin o ana kadar attığı tutar (kuruş/cent).</summary>
    public long Inserted { get; init; }

    /// <summary>O ana kadar verilen tutar (kuruş/cent).</summary>
    public long Dispensed { get; init; }

    public bool IsIdle => Operation == "idle";
}

/// <summary>Tam ödeme/para çekme akışının sonucu.</summary>
public sealed record CashmaticPaymentResult
{
    /// <summary>İstenen tutar (para birimi cinsinden).</summary>
    public decimal RequestedAmount { get; init; }

    /// <summary>Müşterinin attığı toplam.</summary>
    public decimal Inserted { get; init; }

    /// <summary>Cihazın verdiği toplam (para üstü / çekilen).</summary>
    public decimal Dispensed { get; init; }

    /// <summary>
    /// Cihazın veremediği para üstü. 0'dan büyükse kasiyer farkı elden vermeli
    /// (Odoo bu durumda kasiyere uyarı gösterir).
    /// </summary>
    public decimal NotDispensed { get; init; }

    /// <summary>Akış kasiyer tarafından iptal edildi mi.</summary>
    public bool Cancelled { get; init; }

    public bool Completed => !Cancelled;
}

/// <summary>Cihazdan hata yanıtı geldiğinde fırlatılır.</summary>
public sealed class CashmaticException : Exception
{
    public CashmaticException(string message, int? httpStatus = null, int? apiCode = null)
        : base(message)
    {
        HttpStatus = httpStatus;
        ApiCode = apiCode;
    }

    /// <summary>HTTP durum kodu (401/403 → token yenileme gerekir).</summary>
    public int? HttpStatus { get; }

    /// <summary>Cihaz API'sinin döndürdüğü code alanı (0 = başarı).</summary>
    public int? ApiCode { get; }

    public bool IsAuthError => HttpStatus is 401 or 403;
}
