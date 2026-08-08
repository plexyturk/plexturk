using System.Net;
using System.Net.Sockets;
using System.Text;
using CaisseAp.Client;
using Xunit;

namespace CaisseAp.Client.Tests;

public class CaisseApProtocolTests
{
    private static CaisseApClientOptions Options(int port = 8888) => new()
    {
        Host = "127.0.0.1",
        Port = port,
    };

    [Fact]
    public void Serialize_puts_cz_first_and_uses_tag_len_value()
    {
        var frame = CaisseApProtocol.Serialize(new Dictionary<string, string>
        {
            ["CA"] = "01",
            ["CZ"] = "0300",
            ["CB"] = "11245",
        });
        // CZ önce, sonra diğerleri: CZ + 004 + 0300, CA + 002 + 01, CB + 005 + 11245
        Assert.Equal("CZ0040300CA00201CB00511245", frame);
    }

    [Fact]
    public void TryParse_roundtrips_serialize()
    {
        var tags = CaisseApProtocol.BuildPaymentTags(Options(), 112.45m, new CaisseApPaymentOptions());
        var parsed = CaisseApProtocol.TryParse(CaisseApProtocol.Serialize(tags));
        Assert.NotNull(parsed);
        Assert.Equal(tags, parsed);
    }

    [Fact]
    public void TryParse_returns_null_for_truncated_frame()
    {
        var frame = CaisseApProtocol.Serialize(new Dictionary<string, string>
        {
            ["CZ"] = "0300",
            ["CB"] = "11245",
        });
        Assert.Null(CaisseApProtocol.TryParse(frame[..^3])); // son 3 karakter eksik
        Assert.NotNull(CaisseApProtocol.TryParse(frame));
    }

    [Theory]
    [InlineData(112.45, "11245")]
    [InlineData(0.05, "05")]     // referans istemcideki zfill(2)
    [InlineData(0.00, "00")]
    [InlineData(1500, "150000")]
    public void FormatAmount_matches_reference_client(decimal amount, string expected)
        => Assert.Equal(expected, CaisseApProtocol.FormatAmount(amount, 2));

    [Fact]
    public void FormatAmount_rejects_more_than_12_digits()
        => Assert.Throws<CaisseApException>(() =>
            CaisseApProtocol.FormatAmount(99_999_999_999.99m, 2));

    [Fact]
    public void BuildPaymentTags_debit_and_credit()
    {
        var debit = CaisseApProtocol.BuildPaymentTags(Options(), 10m, new CaisseApPaymentOptions());
        Assert.Equal("0", debit["CD"]);
        Assert.Equal("1000", debit["CB"]);
        Assert.Equal("0300", debit["CZ"]);
        Assert.Equal("978", debit["CE"]);
        Assert.False(debit.ContainsKey("CC"));

        var credit = CaisseApProtocol.BuildPaymentTags(Options(), -10m, new CaisseApPaymentOptions());
        Assert.Equal("1", credit["CD"]);
        Assert.Equal("1000", credit["CB"]);

        var check = CaisseApProtocol.BuildPaymentTags(Options(), 10m,
            new CaisseApPaymentOptions { UseCheck = true });
        Assert.Equal("00C", check["CC"]);
    }

    [Fact]
    public void ToResult_maps_success_with_card_details()
    {
        var result = CaisseApProtocol.ToResult(new Dictionary<string, string>
        {
            ["AE"] = "10",
            ["CC"] = "00B",
            ["CI"] = "2",
            ["AC"] = "123456",
            ["AA"] = "497010######1234",
            ["AB"] = "2711",
        }, 112.45m);

        Assert.True(result.Approved);
        Assert.Equal("Banka kartı (temassız)", result.PaymentModeName);
        Assert.Equal("123456", result.AuthorizationNumber);
        Assert.Equal("497010######1234", result.MaskedCardNumber);
    }

    [Fact]
    public void ToResult_maps_failure_reason()
    {
        var result = CaisseApProtocol.ToResult(new Dictionary<string, string>
        {
            ["AE"] = "01",
            ["AF"] = "11",
        }, 10m);

        Assert.False(result.Approved);
        Assert.Equal("Müşteri/kasiyer vazgeçti (abandon)", result.FailureReason);
    }

    [Fact]
    public async Task Client_full_flow_against_inprocess_tcp_server()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using var server = await listener.AcceptTcpClientAsync();
            var stream = server.GetStream();
            var buffer = new byte[1024];
            var read = await stream.ReadAsync(buffer);
            var request = CaisseApProtocol.TryParse(Encoding.ASCII.GetString(buffer, 0, read));
            Assert.NotNull(request);
            Assert.Equal("11245", request["CB"]);
            Assert.Equal("0", request["CD"]);

            var answer = new Dictionary<string, string>(request)
            {
                ["AE"] = "10",
                ["CC"] = "001",
                ["AC"] = "654321",
            };
            var frame = CaisseApProtocol.Serialize(answer);
            // Yanıtı iki parçada gönder: istemci frame bütünlüğünü uzunluklardan doğrulamalı
            var half = frame.Length / 2;
            await stream.WriteAsync(Encoding.ASCII.GetBytes(frame[..half]));
            await Task.Delay(50);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(frame[half..]));
        });

        var client = new CaisseApClient(Options(port));
        var result = await client.PayAsync(112.45m);

        Assert.True(result.Approved);
        Assert.Equal("654321", result.AuthorizationNumber);
        Assert.Equal("Banka kartı (temaslı)", result.PaymentModeName);

        await serverTask;
        listener.Stop();
    }
}
