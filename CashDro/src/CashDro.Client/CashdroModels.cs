namespace CashDro.Client;

/// <summary>
/// Cashdro3WS "startOperation" type kodları.
/// Kaynak: OCA pos_cashdro modülünden çıkarılan protokol; tam liste resmî
/// "CashDro Integration Document" içindedir.
/// </summary>
public enum CashdroOperationType
{
    /// <summary>Satış (müşteri para atar, cihaz para üstünü verir).</summary>
    Sale = 4,
}

/// <summary>askOperation yanıtındaki operasyon durumu.</summary>
public sealed record CashdroOperationStatus
{
    /// <summary>Ham durum kodu. "F" = Finished (tamamlandı).</summary>
    public required string State { get; init; }

    /// <summary>Müşterinin cihaza attığı toplam (kuruş/cent cinsinden tam sayı).</summary>
    public long TotalIn { get; init; }

    /// <summary>Cihazın verdiği para üstü toplamı (kuruş/cent, yanıt içeriyorsa).</summary>
    public long TotalOut { get; init; }

    /// <summary>Sunucudan dönen ham JSON (loglama/teşhis için).</summary>
    public string RawJson { get; init; } = "";

    public bool IsFinished => State == "F";
}

/// <summary>Tam satış akışının sonucu.</summary>
public sealed record CashdroSaleResult
{
    public required string OperationId { get; init; }
    public required bool Completed { get; init; }

    /// <summary>İstenen tutar (para birimi cinsinden, ör. 12.50).</summary>
    public decimal RequestedAmount { get; init; }

    /// <summary>Müşterinin attığı toplam.</summary>
    public decimal TotalInserted { get; init; }

    /// <summary>Verilen para üstü.</summary>
    public decimal ChangeGiven { get; init; }
}

/// <summary>Cihazdan beklenmeyen/başarısız yanıt geldiğinde fırlatılır.</summary>
public sealed class CashdroException : Exception
{
    public CashdroException(string message, string? rawResponse = null) : base(message)
        => RawResponse = rawResponse;

    /// <summary>Sunucunun döndürdüğü ham gövde (varsa).</summary>
    public string? RawResponse { get; }
}
