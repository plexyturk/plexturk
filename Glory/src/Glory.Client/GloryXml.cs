using System.Text;
using System.Xml.Linq;

namespace Glory.Client;

/// <summary>
/// Glory bruebox XML zarfı yardımcıları.
///
/// Her istek şu başlıkla başlar: Id (POS adı), SeqNo (11 hane), opsiyonel SessionID.
/// Serileştirilen XML null karakteri (\0) ile sonlandırılır; cihaz yanıtları da
/// kontrol karakterleri içerebilir ve tek frame'de birden çok kök element gelebilir.
/// </summary>
public static class GloryXml
{
    /// <summary>İstek XML'ini kurar: başlık + varsa ek elementler.</summary>
    public static XElement BuildRequest(
        string requestName, string posId, long sequenceNumber, string? sessionId,
        params XElement[] children)
    {
        var root = new XElement(requestName,
            new XElement("Id", posId),
            new XElement("SeqNo", sequenceNumber.ToString().PadLeft(11, '0')));
        if (sessionId is not null)
            root.Add(new XElement("SessionID", sessionId));
        foreach (var child in children)
            root.Add(child);
        return root;
    }

    /// <summary>XML'i cihazın beklediği biçimde serileştirir (sonda \0).</summary>
    public static string Serialize(XElement element) =>
        element.ToString(SaveOptions.DisableFormatting) + "\0";

    /// <summary>
    /// Cihazdan gelen binary frame'i çözer: kontrol karakterlerini temizler,
    /// birden çok kök elementi sarmalayıcı içinde parse eder.
    /// </summary>
    public static IReadOnlyList<XElement> ParseElements(ReadOnlySpan<byte> payload)
    {
        var text = Encoding.UTF8.GetString(payload);
        return ParseElements(text);
    }

    public static IReadOnlyList<XElement> ParseElements(string text)
    {
        var cleaned = text.Replace("\0", "").Replace("\r", "").Trim();
        if (cleaned.Length == 0)
            return Array.Empty<XElement>();
        var wrapped = XElement.Parse($"<wrapper>{cleaned}</wrapper>");
        return wrapped.Elements().ToList();
    }

    /// <summary>Yanıtın result attribute'unu okuyup ada çevirir (0 → SUCCESS).</summary>
    public static string ParseResult(XElement response)
    {
        var attr = response.Attribute("result")?.Value;
        return int.TryParse(attr, out var code)
            ? GloryConstants.ResultName(code)
            : $"UNKNOWN_STATUS_{attr}";
    }

    /// <summary>Cash elementindeki kupürleri çözer (Denomination fv / Piece / Status).</summary>
    public static IReadOnlyList<GloryDenomination> ParseCashElement(XElement cashElement) =>
        cashElement.Descendants("Denomination")
            .Select(d => new GloryDenomination
            {
                Value = long.TryParse(d.Attribute("fv")?.Value, out var fv) ? fv : 0,
                Pieces = int.TryParse(d.Element("Piece")?.Value, out var p) ? p : 0,
                Status = int.TryParse(d.Element("Status")?.Value, out var s)
                    ? (GloryConstants.CurrencyStatus.TryGetValue(s, out var name) ? name : "NA")
                    : "NA",
            })
            .ToList();

    /// <summary>Cash elementindeki toplam tutarı hesaplar (fv × adet).</summary>
    public static long TotalOfCashElement(XElement cashElement) =>
        ParseCashElement(cashElement).Sum(d => d.Value * d.Pieces);

    /// <summary>
    /// StatusResponse içindeki doğrulama gereksinimini çözer:
    /// 0 = gerekmez, 1 = banknot+bozuk, 2 = banknot, 3 = bozuk para.
    /// Sonuç doğrudan CollectRequest'e RequireVerification type olarak verilebilir.
    /// </summary>
    public static int ParseVerificationInfo(XElement statusResponse)
    {
        var infos = statusResponse.Descendants()
            .Where(e => e.Name.LocalName is "RequireVerifyDenomination"
                or "RequireVerifyCollectionContainer" or "RequireVerifyMixStacker")
            .ToList();

        bool RequiresVerify(string devId) => infos.Any(i =>
            i.Attribute("devid")?.Value == devId && i.Attribute("val")?.Value == "1");

        var notes = RequiresVerify("1");
        var coins = RequiresVerify("2");
        return (notes, coins) switch
        {
            (true, true) => 1,
            (true, false) => 2,
            (false, true) => 3,
            _ => 0,
        };
    }
}
