namespace Glory.Client;

/// <summary>Glory cihaz bağlantı ayarları.</summary>
public sealed class GloryClientOptions
{
    /// <summary>Cihazın IP adresi veya host adı.</summary>
    public required string Host { get; init; }

    /// <summary>
    /// WebSocket portu. Boş bırakılırsa cihaz varsayılanı kullanılır:
    /// 3000 (ws) / 3001 (wss).
    /// </summary>
    public int? Port { get; init; }

    /// <summary>wss:// (TLS) kullan. Gerçek cihazlar self-signed sertifikayla wss sunar.</summary>
    public bool UseTls { get; init; }

    /// <summary>Erişim kontrolü açık cihazlarda kullanıcı adı (opsiyonel).</summary>
    public string? Username { get; init; }

    /// <summary>Erişim kontrolü açık cihazlarda şifre (opsiyonel).</summary>
    public string? Password { get; init; }

    /// <summary>XML başlığındaki Id alanı — cihaz loglarında POS'u tanımlar.</summary>
    public string PosId { get; init; } = "DotNetPos";

    /// <summary>Self-signed sertifikaları kabul et (yalnızca yerel ağ için).</summary>
    public bool AllowSelfSignedCertificates { get; init; } = true;

    /// <summary>Bağlantı + el sıkışma adımları için zaman aşımı.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(15);
}

/// <summary>Kasadaki bir kupürün envanter kaydı.</summary>
public sealed record GloryDenomination
{
    /// <summary>Kupür değeri (kuruş/cent, "fv" attribute'u).</summary>
    public required long Value { get; init; }

    /// <summary>Adet.</summary>
    public required int Pieces { get; init; }

    /// <summary>EMPTY / NEAR_EMPTY / EXIST / NEAR_FULL / FULL / MISSING / NA.</summary>
    public required string Status { get; init; }
}

/// <summary>Tam ödeme akışının sonucu.</summary>
public sealed record GloryPaymentResult
{
    /// <summary>SUCCESS, CANCEL, CHANGE_SHORTAGE, ... (GloryConstants.Result).</summary>
    public required string Status { get; init; }

    /// <summary>İstenen tutar (para birimi cinsinden).</summary>
    public decimal RequestedAmount { get; init; }

    /// <summary>Müşterinin attığı toplam.</summary>
    public decimal CashGiven { get; init; }

    /// <summary>Verilen para üstü.</summary>
    public decimal CashReturned { get; init; }

    /// <summary>Cihazın işlem numarası.</summary>
    public string? TransactionId { get; init; }

    public bool Completed => Status is "SUCCESS" or "CHANGE_SHORTAGE";
}

/// <summary>Cihazdan beklenmeyen/başarısız yanıt geldiğinde fırlatılır.</summary>
public sealed class GloryException : Exception
{
    public GloryException(string message, string? rawResponse = null) : base(message)
        => RawResponse = rawResponse;

    public string? RawResponse { get; }
}
