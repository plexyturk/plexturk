using System.Globalization;
using System.Text;

namespace CaisseAp.Client;

/// <summary>
/// Caisse-AP (Concert) telgraf yardımcıları.
///
/// Kaynak: akretion/caisse-ap-ip (GPL) — hem POS istemcisi hem terminal
/// simülatörü. Çerçeveleme: ASCII, ayraçsız ardışık alanlar —
/// ETİKET(2 karakter) + UZUNLUK(3 hane, sıfır dolgulu) + DEĞER.
/// Telgraf daima CZ (protokol sürümü 0300) etiketiyle başlar; diğer
/// etiketlerin sırası önemsizdir. Sonlandırıcı karakter yoktur — bütünlük,
/// uzunluk alanları tüketilerek doğrulanır.
/// </summary>
public static class CaisseApProtocol
{
    public const string ProtocolVersion = "0300";

    /// <summary>AE (işlem durumu) kodları.</summary>
    public static readonly IReadOnlyDictionary<string, string> StatusCodes =
        new Dictionary<string, string>
        {
            ["10"] = "İşlem tamamlandı",
            ["01"] = "İşlem yapılmadı",
            ["11"] = "İstek alındı (anında yanıt modu)",
        };

    /// <summary>AF (başarısızlık nedeni) kodları — yalnızca AE=01 ile gelir.</summary>
    public static readonly IReadOnlyDictionary<string, string> FailureCodes =
        new Dictionary<string, string>
        {
            ["11"] = "Müşteri/kasiyer vazgeçti (abandon)",
            ["08"] = "Zaman aşımı",
            ["04"] = "Reddedildi (red tuşu / kart ters)",
            ["05"] = "İşlem yasak",
            ["09"] = "Protokol hatası (zorunlu etiket eksik)",
        };

    /// <summary>CC (ödeme modu) kodları.</summary>
    public static readonly IReadOnlyDictionary<string, string> PaymentModes =
        new Dictionary<string, string>
        {
            ["001"] = "Banka kartı (temaslı)",
            ["00B"] = "Banka kartı (temassız)",
            ["002"] = "Amex (temaslı)",
            ["00D"] = "Amex (temassız)",
            ["00V"] = "ANCV (tatil çeki)",
            ["00C"] = "Çek",
        };

    /// <summary>
    /// Etiket sözlüğünü telgrafa çevirir: CZ başa alınır, her alan
    /// TAG + LEN(3) + VALUE olarak yazılır.
    /// </summary>
    public static string Serialize(IReadOnlyDictionary<string, string> tags)
    {
        foreach (var (tag, value) in tags)
        {
            if (tag.Length != 2)
                throw new CaisseApException($"Etiket 2 karakter olmalı: '{tag}'");
            if (value.Length is < 1 or > 999)
                throw new CaisseApException($"'{tag}' değeri 1-999 karakter olmalı.");
        }

        var builder = new StringBuilder();
        void Append(string tag, string value) =>
            builder.Append(tag)
                .Append(value.Length.ToString(CultureInfo.InvariantCulture).PadLeft(3, '0'))
                .Append(value);

        if (tags.TryGetValue("CZ", out var version))
            Append("CZ", version);
        foreach (var (tag, value) in tags)
        {
            if (tag != "CZ")
                Append(tag, value);
        }
        return builder.ToString();
    }

    /// <summary>
    /// Telgrafı çözer. Uzunluk alanları tam tüketilmezse (kesik frame)
    /// null döner — çağıran daha fazla veri okumalıdır.
    /// </summary>
    public static Dictionary<string, string>? TryParse(string frame)
    {
        var result = new Dictionary<string, string>();
        var i = 0;
        while (i < frame.Length)
        {
            if (i + 5 > frame.Length)
                return null;
            var tag = frame.Substring(i, 2);
            if (!int.TryParse(frame.AsSpan(i + 2, 3), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var size))
                throw new CaisseApException($"Geçersiz uzunluk alanı ('{tag}').", frame);
            i += 5;
            if (i + size > frame.Length)
                return null;
            result[tag] = frame.Substring(i, size);
            i += size;
        }
        return result;
    }

    /// <summary>
    /// Tutarı protokol biçimine çevirir: tam sayı kuruş, en az 2 en çok 12 hane
    /// (referans istemcideki zfill(2) ve 12 hane sınırı).
    /// </summary>
    public static string FormatAmount(decimal amount, int decimals)
    {
        var cents = (long)Math.Round(
            amount * (decimal)Math.Pow(10, decimals), MidpointRounding.AwayFromZero);
        if (cents < 0)
            throw new CaisseApException("Tutar negatif olamaz (iade için CD=1 kullanılır).");
        var text = cents.ToString(CultureInfo.InvariantCulture);
        if (text.Length > 12)
            throw new CaisseApException($"Tutar çok büyük ({amount}): en fazla 12 hane.");
        return text.PadLeft(2, '0');
    }

    /// <summary>Ödeme isteği etiketlerini kurar. Negatif tutar = iade (CD=1).</summary>
    public static Dictionary<string, string> BuildPaymentTags(
        CaisseApClientOptions options, decimal amount, CaisseApPaymentOptions paymentOptions)
    {
        var tags = new Dictionary<string, string>
        {
            ["CZ"] = ProtocolVersion,
            ["CJ"] = options.ConcertId,
            ["CA"] = options.CaisseNumber,
            ["CE"] = options.CurrencyNumeric,
            ["BA"] = paymentOptions.ImmediateAnswer ? "1" : "0",
            ["CD"] = amount >= 0 ? "0" : "1", // 0 = tahsilat (debit), 1 = iade
            ["CB"] = FormatAmount(Math.Abs(amount), options.CurrencyDecimals),
        };
        if (paymentOptions.UseCheck)
            tags["CC"] = "00C";
        return tags;
    }

    /// <summary>Yanıt etiketlerini sonuca çevirir.</summary>
    public static CaisseApPaymentResult ToResult(
        IReadOnlyDictionary<string, string> tags, decimal requestedAmount)
    {
        var status = tags.GetValueOrDefault("AE")
            ?? throw new CaisseApException("Yanıtta AE (durum) etiketi yok.");
        var failure = tags.GetValueOrDefault("AF");
        var paymentMode = tags.GetValueOrDefault("CC");

        return new CaisseApPaymentResult
        {
            StatusCode = status,
            FailureCode = failure,
            FailureReason = failure is null ? null : FailureCodes.GetValueOrDefault(failure, $"Bilinmeyen ({failure})"),
            RequestedAmount = requestedAmount,
            PaymentModeCode = paymentMode,
            PaymentModeName = paymentMode is null ? null : PaymentModes.GetValueOrDefault(paymentMode, paymentMode),
            ReadingMethod = tags.GetValueOrDefault("CI"),
            AuthorizationNumber = tags.GetValueOrDefault("AC"),
            MaskedCardNumber = tags.GetValueOrDefault("AA"),
            CardAid = tags.GetValueOrDefault("AI"),
            CardExpiry = tags.GetValueOrDefault("AB"),
            SellerContract = tags.GetValueOrDefault("CG"),
            Tags = new Dictionary<string, string>(tags),
        };
    }
}
