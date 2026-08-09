using System.Net;
using System.Net.Sockets;
using System.Text;
using Cashlogy.Client;
using Xunit;

namespace Cashlogy.Client.Tests;

public class CashlogyProtocolTests
{
    [Theory]
    [InlineData(12.50, 1250)]
    [InlineData(0.01, 1)]
    [InlineData(1.15, 115)]
    [InlineData(100, 10000)]
    public void ToDeviceAmount_converts_currency_to_integer_cents(decimal amount, long expected)
        => Assert.Equal(expected, CashlogyClient.ToDeviceAmount(amount));

    [Fact]
    public void BuildTransactionCommand_matches_reference_format()
    {
        // Referans Python: "#C#%s#1#%s#%s#15#15#%s#1#%s#0#0#"
        var command = CashlogyProtocol.BuildTransactionCommand("00001", 1250,
            new CashlogyPaymentOptions());
        Assert.Equal("#C#00001#1#1250#0#15#15#0#1#0#0#0#", command);
    }

    [Fact]
    public void BuildTransactionCommand_sets_flags()
    {
        var command = CashlogyProtocol.BuildTransactionCommand("00042", 999,
            new CashlogyPaymentOptions
            {
                SeeCustomerScreen = true,
                DisplayAcceptButton = true,
                ScreenOnTop = true,
            });
        Assert.Equal("#C#00042#1#999#1#15#15#1#1#1#0#0#", command);
    }

    [Fact]
    public void ParseAnswer_reads_cancel_with_amounts()
    {
        // Referans koddaki örnek: 18€ atılmış, 18€ iade edilmiş
        var result = CashlogyProtocol.ParseAnswer("#WR:CANCEL#1800#1800#0#0#", 17.00m);
        Assert.Equal("CANCEL", result.ResultCode);
        Assert.False(result.Completed);
        Assert.Equal(18.00m, result.Amount1);
        Assert.Equal(18.00m, result.Amount2);
        Assert.Equal(17.00m, result.RequestedAmount);
    }

    [Fact]
    public void ParseAnswer_reads_level_as_completed()
    {
        var result = CashlogyProtocol.ParseAnswer("#WR:LEVEL#1700#0#0#0#", 17.00m);
        Assert.Equal("LEVEL", result.ResultCode);
        Assert.True(result.Completed);
        Assert.Equal(17.00m, result.Amount1);
    }

    [Fact]
    public void ParseAnswer_throws_on_garbage()
        => Assert.Throws<CashlogyException>(() => CashlogyProtocol.ParseAnswer("###"));

    [Fact]
    public async Task Client_full_flow_against_inprocess_tcp_server()
    {
        // Mini PayGate: init'e OK, ödemeye LEVEL yanıtı veren gerçek TCP sunucu
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using var server = await listener.AcceptTcpClientAsync();
            var stream = server.GetStream();
            var buffer = new byte[1024];

            async Task<string> ReadCommandAsync()
            {
                var read = await stream.ReadAsync(buffer);
                return Encoding.ASCII.GetString(buffer, 0, read);
            }

            Assert.Equal("#I#", await ReadCommandAsync());
            await stream.WriteAsync(Encoding.ASCII.GetBytes("#WR:OK#0#0#0#0#"));

            var payment = await ReadCommandAsync();
            Assert.Equal("#C#00007#1#1250#0#15#15#0#1#0#0#0#", payment);
            // Yanıtı iki parçada gönder: istemci '#' ile bitene kadar okumalı
            await stream.WriteAsync(Encoding.ASCII.GetBytes("#WR:LEV"));
            await Task.Delay(50);
            await stream.WriteAsync(Encoding.ASCII.GetBytes("EL#1250#0#0#0#"));

            Assert.Equal("#E#", await ReadCommandAsync());
            await stream.WriteAsync(Encoding.ASCII.GetBytes("#WR:OK#0#0#0#0#"));
        });

        await using (var client = new CashlogyClient(new CashlogyClientOptions
        {
            Host = "127.0.0.1",
            Port = port,
        }))
        {
            var initAnswer = await client.ConnectAsync();
            Assert.Equal("#WR:OK#0#0#0#0#", initAnswer);

            var result = await client.PayAsync(12.50m, operationNumber: "00007");
            Assert.True(result.Completed);
            Assert.Equal("LEVEL", result.ResultCode);
            Assert.Equal(12.50m, result.Amount1);
        } // DisposeAsync → #E#

        await serverTask;
        listener.Stop();
    }
}
