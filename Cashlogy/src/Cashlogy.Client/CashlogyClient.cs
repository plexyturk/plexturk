using System.Net.Sockets;
using System.Text;

namespace Cashlogy.Client;

/// <summary>
/// Azkoyen Cashlogy otomatik nakit çekmecesiyle, cihazı yöneten **PayGate**
/// ara yazılımı üzerinden konuşan istemci.
///
/// Önemli: CashDro/Glory/Cashmatic'in aksine burada cihazın kendisiyle değil,
/// Windows üzerinde çalışan Azkoyen PayGate yazılımıyla TCP soket üzerinden
/// konuşulur. Protokol '#' ayraçlı ASCII komut/yanıt çiftleridir; her komut tek
/// parça gönderilir, yanıt tek parça okunur (ödeme yanıtı müşteri parayı
/// atana kadar gelmez).
/// </summary>
public sealed class CashlogyClient : IAsyncDisposable
{
    private static readonly Encoding Ascii = Encoding.ASCII;

    private readonly CashlogyClientOptions _options;
    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private TcpClient? _tcp;
    private NetworkStream? _stream;

    public CashlogyClient(CashlogyClientOptions options) => _options = options;

    public bool IsConnected => _tcp?.Connected == true;

    /// <summary>Para birimi tutarını protokolün beklediği tam sayı kuruş değerine çevirir.</summary>
    public static long ToDeviceAmount(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    /// <summary>PayGate'e bağlanır ve #I# ile cihazı başlatır; init yanıtını döner.</summary>
    public async Task<string> ConnectAsync(CancellationToken ct = default)
    {
        _tcp = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.ConnectTimeout);
        try
        {
            await _tcp.ConnectAsync(_options.Host, _options.Port, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CashlogyException(
                $"PayGate'e bağlanılamadı ({_options.Host}:{_options.Port}).");
        }
        _stream = _tcp.GetStream();

        return await SendCommandAsync(CashlogyProtocol.InitCommand, _options.CommandTimeout, ct);
    }

    /// <summary>
    /// Ödeme başlatır ve PayGate'in sonucu dönmesini bekler (müşteri parayı
    /// atana ya da işlemi iptal edene kadar bloklar).
    /// </summary>
    public async Task<CashlogyPaymentResult> PayAsync(
        decimal amount,
        string operationNumber = "00001",
        CashlogyPaymentOptions? paymentOptions = null,
        CancellationToken ct = default)
    {
        var command = CashlogyProtocol.BuildTransactionCommand(
            operationNumber, ToDeviceAmount(amount), paymentOptions ?? new CashlogyPaymentOptions());
        var answer = await SendCommandAsync(command, _options.PaymentTimeout, ct);
        return CashlogyProtocol.ParseAnswer(answer, amount);
    }

    /// <summary>PayGate arka ofis ekranını kasiyer ekranında açar (sayım, boşaltma vb.).</summary>
    public Task<string> ShowBackofficeAsync(CancellationToken ct = default) =>
        SendCommandAsync(CashlogyProtocol.BackofficeCommand, _options.CommandTimeout, ct);

    /// <summary>#E# ile oturumu kapatır (bağlantıyı koparmaz).</summary>
    public Task<string> ExitAsync(CancellationToken ct = default) =>
        SendCommandAsync(CashlogyProtocol.ExitCommand, _options.CommandTimeout, ct);

    /// <summary>
    /// Tek komut/yanıt çifti: komutu yazar, '#' ile biten tek yanıt telgrafını okur.
    /// PayGate istek başına tek yanıt döndürür (referans koddaki send/recv çifti).
    /// </summary>
    internal async Task<string> SendCommandAsync(
        string command, TimeSpan timeout, CancellationToken ct)
    {
        if (_stream is null)
            throw new CashlogyException("Bağlantı kurulmadan komut gönderilemez.");

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);
        var token = timeoutCts.Token;

        await _ioLock.WaitAsync(token);
        try
        {
            await _stream.WriteAsync(Ascii.GetBytes(command), token);

            var buffer = new byte[1024];
            var answer = new StringBuilder();
            while (true)
            {
                var read = await _stream.ReadAsync(buffer, token);
                if (read == 0)
                    throw new CashlogyException("PayGate bağlantıyı kapattı.", answer.ToString());
                answer.Append(Ascii.GetString(buffer, 0, read));

                // Telgraf '#' ile biter; tamamlanana kadar okumaya devam et
                var text = answer.ToString().TrimEnd('\r', '\n', ' ');
                if (text.Length > 1 && text.EndsWith('#'))
                    return text;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CashlogyException($"PayGate yanıtı zaman aşımına uğradı ({command[..Math.Min(4, command.Length)]}...).");
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_stream is not null && IsConnected)
        {
            try
            {
                await ExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(2)).Token);
            }
            catch (Exception ex) when (ex is CashlogyException or OperationCanceledException or IOException)
            {
                // Kapanışta en iyi çaba; bağlantı zaten kopmuş olabilir
            }
        }
        _stream?.Dispose();
        _tcp?.Dispose();
        _ioLock.Dispose();
    }
}
