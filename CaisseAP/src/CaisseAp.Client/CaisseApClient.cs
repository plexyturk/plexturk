using System.Net.Sockets;
using System.Text;

namespace CaisseAp.Client;

/// <summary>
/// Ingenico/Verifone kart POS terminalleriyle Caisse-AP over IP (Concert)
/// protokolü üzerinden konuşan istemci.
///
/// Referans istemci (akretion/caisse-ap-ip) her işlem için yeni TCP bağlantısı
/// açar: bağlan → tek telgraf gönder → tek yanıt oku → kapat. BA=0 modunda
/// yanıt, müşteri kartı okutup işlem bitene kadar gelmez.
/// </summary>
public sealed class CaisseApClient
{
    private static readonly Encoding Ascii = Encoding.ASCII;

    private readonly CaisseApClientOptions _options;

    public CaisseApClient(CaisseApClientOptions options) => _options = options;

    /// <summary>
    /// Ödeme (veya negatif tutarla iade) işlemi yürütür ve terminalin
    /// sonucunu döner. Müşteri kartı okutana kadar bloklar (BA=0).
    /// </summary>
    public async Task<CaisseApPaymentResult> PayAsync(
        decimal amount,
        CaisseApPaymentOptions? paymentOptions = null,
        CancellationToken ct = default)
    {
        var tags = CaisseApProtocol.BuildPaymentTags(
            _options, amount, paymentOptions ?? new CaisseApPaymentOptions());
        var responseTags = await SendFrameAsync(CaisseApProtocol.Serialize(tags), ct);
        return CaisseApProtocol.ToResult(responseTags, amount);
    }

    /// <summary>
    /// Tek işlem/tek bağlantı döngüsü: bağlan, telgrafı yaz, uzunluk alanları
    /// tam tüketilene kadar yanıtı oku, bağlantıyı kapat.
    /// </summary>
    internal async Task<Dictionary<string, string>> SendFrameAsync(
        string frame, CancellationToken ct)
    {
        using var tcp = new TcpClient();

        using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            connectCts.CancelAfter(_options.ConnectTimeout);
            try
            {
                await tcp.ConnectAsync(_options.Host, _options.Port, connectCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new CaisseApException(
                    $"Terminale bağlanılamadı ({_options.Host}:{_options.Port}).");
            }
        }

        using var responseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        responseCts.CancelAfter(_options.PaymentTimeout);
        var token = responseCts.Token;

        var stream = tcp.GetStream();
        try
        {
            await stream.WriteAsync(Ascii.GetBytes(frame), token);

            var buffer = new byte[1024];
            var received = new StringBuilder();
            while (true)
            {
                var read = await stream.ReadAsync(buffer, token);
                if (read == 0)
                    throw new CaisseApException(
                        "Terminal yanıt vermeden bağlantıyı kapattı.", received.ToString());
                received.Append(Ascii.GetString(buffer, 0, read));

                // Telgrafın sonlandırıcısı yok: uzunluk alanları tam
                // tüketildiğinde yanıt tamamlanmış demektir
                var parsed = CaisseApProtocol.TryParse(received.ToString());
                if (parsed is not null)
                    return parsed;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CaisseApException("Terminal yanıtı zaman aşımına uğradı.");
        }
    }
}
