using System.Globalization;

namespace Cashlogy.Client;

/// <summary>
/// Cashlogy PayGate telgraf yardımcıları: '#' ayraçlı ASCII komutlar.
///
/// Kaynak: AwesomeFoodCoops/posbox-image → hw_cashlogy/controllers/main.py
/// (AGPL). Komutlar:
///   #I#  init, #E#  exit, #G#1#...#  arka ofis ekranı (13 buton bayrağı),
///   #C#opnum#1#tutar#müşteriEkranı#15#15#onayButonu#1#enÜstte#0#0#  ödeme.
/// Yanıt örnekleri (referans kod yorumlarından):
///   #WR:LEVEL#1700#0#0#0#     → tamamlandı
///   #WR:CANCEL#1800#1800#0#0# → iptal (atılan, iade edilen)
/// </summary>
public static class CashlogyProtocol
{
    public const string InitCommand = "#I#";
    public const string ExitCommand = "#E#";

    /// <summary>Arka ofis ekranı — 13 adet "1", ekranda gösterilecek aktif butonlar.</summary>
    public const string BackofficeCommand = "#G#1#1#1#1#1#1#1#1#1#1#1#1#1#";

    /// <summary>
    /// Ödeme komutunu kurar. Tutar tam sayı kuruş; operasyon numarası takip
    /// içindir (referans kod "00001" biçiminde kullanır).
    /// </summary>
    public static string BuildTransactionCommand(
        string operationNumber, long amountInCents, CashlogyPaymentOptions options) =>
        string.Format(CultureInfo.InvariantCulture,
            "#C#{0}#1#{1}#{2}#15#15#{3}#1#{4}#0#0#",
            operationNumber,
            amountInCents,
            options.SeeCustomerScreen ? 1 : 0,
            options.DisplayAcceptButton ? 1 : 0,
            options.ScreenOnTop ? 1 : 0);

    /// <summary>
    /// PayGate yanıtını çözer: "#WR:CANCEL#1800#1800#0#0#" →
    /// (ResultCode=CANCEL, alanlar). "WR:" öneki soyulur.
    /// </summary>
    public static CashlogyPaymentResult ParseAnswer(
        string answer, decimal requestedAmount = 0m)
    {
        var tokens = answer.Trim().Trim('#').Split('#');
        if (tokens.Length == 0 || tokens[0].Length == 0)
            throw new CashlogyException("PayGate yanıtı çözümlenemedi.", answer);

        var resultCode = tokens[0].StartsWith("WR:", StringComparison.OrdinalIgnoreCase)
            ? tokens[0][3..].ToUpperInvariant()
            : tokens[0].ToUpperInvariant();

        return new CashlogyPaymentResult
        {
            ResultCode = resultCode,
            RequestedAmount = requestedAmount,
            Amount1 = ParseCents(tokens, 1),
            Amount2 = ParseCents(tokens, 2),
            RawAnswer = answer,
        };
    }

    private static decimal ParseCents(string[] tokens, int index) =>
        index < tokens.Length &&
        long.TryParse(tokens[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out var cents)
            ? cents / 100m
            : 0m;
}
