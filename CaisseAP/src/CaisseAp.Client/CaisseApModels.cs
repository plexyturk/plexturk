namespace CaisseAp.Client;

/// <summary>Caisse-AP terminal bağlantı ayarları.</summary>
public sealed class CaisseApClientOptions
{
    /// <summary>Terminalin IP adresi veya host adı.</summary>
    public required string Host { get; init; }

    /// <summary>Terminalin Caisse-AP TCP portu (yaygın varsayılan: 8888).</summary>
    public int Port { get; init; } = 8888;

    /// <summary>Kasa numarası — CA etiketi (ör. "01").</summary>
    public string CaisseNumber { get; init; } = "01";

    /// <summary>Concert protokol kimliği — CJ etiketi (12 karakter).</summary>
    public string ConcertId { get; init; } = "012345678901";

    /// <summary>Para birimi ISO 4217 sayısal kodu — CE etiketi (EUR=978, TRY=949).</summary>
    public string CurrencyNumeric { get; init; } = "978";

    /// <summary>Para biriminin ondalık basamak sayısı (EUR/TRY: 2).</summary>
    public int CurrencyDecimals { get; init; } = 2;

    /// <summary>Bağlantı kurma zaman aşımı.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Yanıt bekleme zaman aşımı. Yanıt, müşteri kartı okutup işlem bitene
    /// kadar gelmez (referans istemci 180 sn kullanır).
    /// </summary>
    public TimeSpan PaymentTimeout { get; init; } = TimeSpan.FromSeconds(180);
}

/// <summary>Ödeme isteği seçenekleri.</summary>
public sealed record CaisseApPaymentOptions
{
    /// <summary>Çek yazdırma özelliğini kullan (CC=00C ile istek).</summary>
    public bool UseCheck { get; init; }

    /// <summary>
    /// BA=1: terminal isteği aldığını hemen bildirir (AE=11), işlem sonucu
    /// beklenmez. Varsayılan BA=0: yanıt işlem bitince gelir.
    /// </summary>
    public bool ImmediateAnswer { get; init; }
}

/// <summary>Ödeme yanıtının çözümlenmiş hali.</summary>
public sealed record CaisseApPaymentResult
{
    /// <summary>AE etiketi: "10" işlem tamam, "01" yapılmadı, "11" istek alındı (BA=1).</summary>
    public required string StatusCode { get; init; }

    /// <summary>AF etiketi (yalnızca başarısızlıkta): 11 vazgeçme, 08 zaman aşımı, 04 red, 05 yasak, 09 protokol hatası.</summary>
    public string? FailureCode { get; init; }

    /// <summary>FailureCode'un okunur açıklaması.</summary>
    public string? FailureReason { get; init; }

    /// <summary>İstenen tutar (para birimi cinsinden).</summary>
    public decimal RequestedAmount { get; init; }

    /// <summary>CC etiketi: kullanılan ödeme modu kodu (001 temaslı kart, 00B temassız...).</summary>
    public string? PaymentModeCode { get; init; }

    /// <summary>Ödeme modunun okunur adı.</summary>
    public string? PaymentModeName { get; init; }

    /// <summary>CI etiketi: kart okuma yöntemi (1 temaslı, 2 temassız).</summary>
    public string? ReadingMethod { get; init; }

    /// <summary>AC etiketi: provizyon/otorizasyon numarası.</summary>
    public string? AuthorizationNumber { get; init; }

    /// <summary>AA etiketi: maskeli kart numarası (ör. 123456######7890).</summary>
    public string? MaskedCardNumber { get; init; }

    /// <summary>AI etiketi: kartın AID'i.</summary>
    public string? CardAid { get; init; }

    /// <summary>AB etiketi: kart son kullanma (YYMM).</summary>
    public string? CardExpiry { get; init; }

    /// <summary>CG etiketi: üye işyeri sözleşme numarası.</summary>
    public string? SellerContract { get; init; }

    /// <summary>Yanıttaki tüm etiketler (ham erişim).</summary>
    public required IReadOnlyDictionary<string, string> Tags { get; init; }

    /// <summary>İşlem onaylandı mı (AE=10).</summary>
    public bool Approved => StatusCode == "10";

    /// <summary>İstek alındı onayı mı (BA=1 modunda AE=11).</summary>
    public bool Acknowledged => StatusCode == "11";
}

/// <summary>Terminalden beklenmeyen/bozuk yanıt geldiğinde fırlatılır.</summary>
public sealed class CaisseApException : Exception
{
    public CaisseApException(string message, string? rawFrame = null) : base(message)
        => RawFrame = rawFrame;

    public string? RawFrame { get; }
}
