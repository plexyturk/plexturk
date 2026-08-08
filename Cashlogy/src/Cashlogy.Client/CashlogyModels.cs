namespace Cashlogy.Client;

/// <summary>Cashlogy PayGate bağlantı ayarları.</summary>
public sealed class CashlogyClientOptions
{
    /// <summary>PayGate ara yazılımının çalıştığı makinenin IP adresi/host adı.</summary>
    public required string Host { get; init; }

    /// <summary>
    /// PayGate TCP portu. Referans kodda tamamen konfigürasyondur;
    /// sahada yaygın kullanılan varsayılan 8092'dir.
    /// </summary>
    public int Port { get; init; } = 8092;

    /// <summary>Bağlantı kurma zaman aşımı.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Ödeme yanıtı bekleme zaman aşımı. Müşterinin parayı ataması dakikalar
    /// sürebilir; PayGate yanıtı ödeme bitince tek parça döner.
    /// </summary>
    public TimeSpan PaymentTimeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Ödeme dışındaki komutlar için yanıt zaman aşımı.</summary>
    public TimeSpan CommandTimeout { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>#C# ödeme komutunun ekran/davranış bayrakları.</summary>
public sealed record CashlogyPaymentOptions
{
    /// <summary>Müşteri ekranını göster.</summary>
    public bool SeeCustomerScreen { get; init; }

    /// <summary>Kasiyerin para üstünü onaylayacağı butonu göster.</summary>
    public bool DisplayAcceptButton { get; init; }

    /// <summary>PayGate penceresini en üstte tut.</summary>
    public bool ScreenOnTop { get; init; }
}

/// <summary>Ödeme yanıtının çözümlenmiş hali.</summary>
public sealed record CashlogyPaymentResult
{
    /// <summary>Yanıt kodu: "LEVEL" (tamamlandı), "CANCEL" (iptal) vb.</summary>
    public required string ResultCode { get; init; }

    /// <summary>İstenen tutar (para birimi cinsinden).</summary>
    public decimal RequestedAmount { get; init; }

    /// <summary>
    /// Yanıttaki 1. sayısal alan (para birimine çevrilmiş).
    /// Referans koddaki örneklere göre: iptalde müşterinin attığı tutar,
    /// başarıda tahsil edilen tutar.
    /// </summary>
    public decimal Amount1 { get; init; }

    /// <summary>Yanıttaki 2. sayısal alan: iptalde iade edilen tutar.</summary>
    public decimal Amount2 { get; init; }

    /// <summary>PayGate'ten dönen ham yanıt (loglama/teşhis için).</summary>
    public required string RawAnswer { get; init; }

    public bool Completed => ResultCode != "CANCEL";
}

/// <summary>PayGate'ten beklenmeyen/bozuk yanıt geldiğinde fırlatılır.</summary>
public sealed class CashlogyException : Exception
{
    public CashlogyException(string message, string? rawAnswer = null) : base(message)
        => RawAnswer = rawAnswer;

    public string? RawAnswer { get; }
}
