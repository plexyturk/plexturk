using System.Globalization;
using CashDro.Client;
using Cashlogy.Client;
using Cashmatic.Client;
using Glory.Client;
using PosSim.Core;

namespace PosSim.Demo;

/// <summary>POS ekranına yansıyan tek işlem durumu.</summary>
public sealed class PosTransaction
{
    public DeviceKind Device { get; init; }
    public string Phase { get; set; } = "idle";       // idle | running | done
    public string Status { get; set; } = "";           // cihazdan gelen ham durum
    public long Requested { get; set; }
    public long Inserted { get; set; }
    public long Dispensed { get; set; }
    public long NotDispensed { get; set; }
    public string? Outcome { get; set; }               // success | cancelled | error
    public string? Detail { get; set; }
    public string? Reference { get; set; }
}

/// <summary>
/// POS tarafı: seçilen cihazın GERÇEK istemci kütüphanesiyle ödeme yürütür.
/// Her cihazın ilerleme bilgisini nasıl verdiği farklıdır ve bu fark burada
/// olduğu gibi görünür — Cashlogy'de ara bilgi hiç yoktur.
/// </summary>
public sealed class PosRunner(DemoHub hub)
{
    private CancellationTokenSource? _cancellation;

    public PosTransaction? Current { get; private set; }

    public bool IsBusy => Current?.Phase == "running";

    public void Cancel() => _cancellation?.Cancel();

    public async Task RunAsync(DeviceKind device, decimal amount, string deviceHost, int httpPort, int tcpPort)
    {
        var reference = "FIS-" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
        var transaction = new PosTransaction
        {
            Device = device,
            Phase = "running",
            Requested = (long)Math.Round(amount * 100),
            Reference = reference,
            Status = "başlatılıyor",
        };
        Current = transaction;
        hub.PublishState(transaction);
        hub.Log(device, $"{DeviceCatalog.Get(device).Name} istemcisi ile ödeme başlatılıyor: {Euro.Format(transaction.Requested)}");

        _cancellation = new CancellationTokenSource();
        var token = _cancellation.Token;

        try
        {
            switch (device)
            {
                case DeviceKind.CashDro:
                    await RunCashDroAsync(transaction, amount, deviceHost, httpPort, token);
                    break;
                case DeviceKind.Glory:
                    await RunGloryAsync(transaction, amount, deviceHost, httpPort, token);
                    break;
                case DeviceKind.Cashmatic:
                    await RunCashmaticAsync(transaction, amount, reference, deviceHost, httpPort, token);
                    break;
                case DeviceKind.Cashlogy:
                    await RunCashlogyAsync(transaction, amount, deviceHost, tcpPort, token);
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // Kasiyer iptali normal bir sonuçtur, hata değil.
            transaction.Outcome ??= "cancelled";
            transaction.Detail ??= "kasiyer iptal etti";
            hub.Log(device, "İşlem kasiyer tarafından iptal edildi");
        }
        catch (Exception ex)
        {
            transaction.Outcome = "error";
            transaction.Detail = ex.Message;
            hub.Log(device, "HATA: " + ex.Message);
        }
        finally
        {
            transaction.Phase = "done";
            transaction.Status = "";
            hub.PublishState(transaction);
            hub.Log(device, "Sonuç: " + (transaction.Outcome ?? "-")
                + (transaction.Detail is null ? "" : " — " + transaction.Detail));
            _cancellation = null;
        }
    }

    // --------------------------------------------------------------- CashDro

    private async Task RunCashDroAsync(
        PosTransaction transaction, decimal amount, string host, int port, CancellationToken token)
    {
        using var client = new CashdroClient(new CashdroClientOptions
        {
            BaseAddress = new Uri($"http://{host}:{port}"),
            UserName = "demo",
            Password = "demo",
            PosId = "1",
            PosUser = "kasiyer1",
            PollInterval = TimeSpan.FromMilliseconds(250),
        });

        // CashDro ilerlemeyi yoklama yanıtlarında taşır.
        var progress = new Progress<CashdroOperationStatus>(status =>
        {
            transaction.Status = "state=" + status.State;
            transaction.Inserted = status.TotalIn;
            hub.PublishState(transaction);
        });

        var result = await client.ExecuteSaleAsync(amount, progress, token);

        if (result.Completed)
        {
            transaction.Inserted = (long)Math.Round(result.TotalInserted * 100);
            transaction.Dispensed = (long)Math.Round(result.ChangeGiven * 100);
            // Cashdro3WS "verilemeyen para üstü" alanı taşımaz; POS farkı
            // kendisi hesaplar: atılan − istenen − verilen.
            transaction.NotDispensed = Math.Max(0,
                transaction.Inserted - transaction.Requested - transaction.Dispensed);
            transaction.Outcome = transaction.Inserted > 0 ? "success" : "cancelled";
            transaction.Detail = transaction.Inserted > 0
                ? $"operationId {result.OperationId}"
                : "cihazda iptal edildi";
        }
        else
        {
            transaction.Outcome = "cancelled";
            transaction.Detail = "POS iptal etti (finishOperation)";
        }
    }

    // ----------------------------------------------------------------- Glory

    private async Task RunGloryAsync(
        PosTransaction transaction, decimal amount, string host, int port, CancellationToken token)
    {
        await using var client = new GloryClient(new GloryClientOptions
        {
            Host = host,
            Port = port,
            UseTls = false,
            PosId = "FusionPos",
        });

        // Glory durumu kendisi iter — POS yoklamaz.
        client.OnStatusChanged += status =>
        {
            transaction.Status = status;
            hub.PublishState(transaction);
            hub.Log(DeviceKind.Glory, "StatusChangeEvent: " + status);
        };
        client.OnAmountInserted += inserted =>
        {
            transaction.Inserted = inserted;
            hub.PublishState(transaction);
        };
        client.OnDeviceError += error => hub.Log(DeviceKind.Glory, "Cihaz hatası: " + error);

        await client.ConnectAsync(token);
        hub.Log(DeviceKind.Glory, $"Bağlandı, kasada {client.Inventory.Count} kupür türü var");

        GloryPaymentResult result;
        try
        {
            result = await client.PayAsync(amount, token);
        }
        catch (OperationCanceledException)
        {
            // Glory'de iptal ayrı bir komuttur: cihaz hâlâ para bekliyor olabilir.
            await client.CancelPaymentAsync(CancellationToken.None);
            transaction.Outcome = "cancelled";
            transaction.Detail = "POS iptal etti (ChangeCancelRequest)";
            throw;
        }

        transaction.Inserted = (long)Math.Round(result.CashGiven * 100);
        transaction.Dispensed = (long)Math.Round(result.CashReturned * 100);
        transaction.Detail = $"result={result.Status}"
            + (result.TransactionId is null ? "" : $" · işlem {result.TransactionId}");
        transaction.Outcome = result.Status switch
        {
            "SUCCESS" => "success",
            "CHANGE_SHORTAGE" => "success",
            "CANCEL" => "cancelled",
            _ => "error",
        };
        transaction.NotDispensed = Math.Max(0,
            transaction.Inserted - transaction.Requested - transaction.Dispensed);
    }

    // ------------------------------------------------------------- Cashmatic

    private async Task RunCashmaticAsync(
        PosTransaction transaction, decimal amount, string reference,
        string host, int port, CancellationToken token)
    {
        using var client = new CashmaticClient(new CashmaticClientOptions
        {
            Host = host,
            Port = port,
            UseHttps = false,
            Username = "demo",
            Password = "demo",
            PollInterval = TimeSpan.FromMilliseconds(250),
        });

        client.OnTransactionProgress += status =>
        {
            transaction.Status = status.Operation;
            transaction.Inserted = status.Inserted;
            hub.PublishState(transaction);
        };

        var result = await client.PayAsync(amount, reference, token);

        transaction.Inserted = (long)Math.Round(result.Inserted * 100);
        transaction.Dispensed = (long)Math.Round(result.Dispensed * 100);
        transaction.NotDispensed = (long)Math.Round(result.NotDispensed * 100);
        transaction.Outcome = result.Cancelled ? "cancelled" : "success";
        transaction.Detail = result.NotDispensed > 0
            ? $"{result.NotDispensed:0.00} € verilemedi — elden verin"
            : $"referans {reference}";
    }

    // -------------------------------------------------------------- Cashlogy

    private async Task RunCashlogyAsync(
        PosTransaction transaction, decimal amount, string host, int port, CancellationToken token)
    {
        await using var client = new CashlogyClient(new CashlogyClientOptions
        {
            Host = host,
            Port = port,
        });

        transaction.Status = "PayGate bağlantısı";
        hub.PublishState(transaction);
        await client.ConnectAsync(token);

        // Cashlogy'de ara durum yoktur: tek yanıt gelene kadar POS kör bekler.
        transaction.Status = "yanıt bekleniyor (ara durum yok)";
        hub.PublishState(transaction);
        hub.Log(DeviceKind.Cashlogy, "PayGate tek yanıt döndürene kadar ilerleme bilgisi gelmez");

        CashlogyPaymentResult result;
        try
        {
            result = await client.PayAsync(amount, "00042", ct: token);
        }
        catch (OperationCanceledException)
        {
            // PayGate protokolünde POS'tan iptal komutu yoktur; iptal cihazın
            // kendi ekranından yapılır. POS yalnızca beklemeyi bırakabilir.
            transaction.Outcome = "cancelled";
            transaction.Detail = "PayGate'te iptal komutu yok — cihazdan iptal edilmeli";
            throw;
        }

        transaction.Detail = "ham yanıt: " + result.RawAnswer;
        if (result.ResultCode == "LEVEL")
        {
            transaction.Inserted = (long)Math.Round(result.Amount1 * 100);
            transaction.Outcome = "success";
        }
        else if (result.ResultCode == "CANCEL")
        {
            transaction.Inserted = 0;
            transaction.Dispensed = (long)Math.Round(result.Amount2 * 100);
            transaction.Outcome = "cancelled";
        }
        else
        {
            transaction.Outcome = "error";
        }
    }
}
