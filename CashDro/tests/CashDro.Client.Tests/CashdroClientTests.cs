using System.Net;
using CashDro.Client;
using Xunit;

namespace CashDro.Client.Tests;

public class CashdroClientTests
{
    private static CashdroClientOptions Options => new()
    {
        BaseAddress = new Uri("https://192.168.1.50"),
        UserName = "user",
        Password = "pass",
        PosId = "1",
        PosUser = "kasiyer",
    };

    [Theory]
    [InlineData(12.50, 1250)]
    [InlineData(0.01, 1)]
    [InlineData(19.99, 1999)]
    [InlineData(100, 10000)]
    // Floating-point artıklarına karşı yuvarlama şart (Odoo kodu Math.round kullanıyor).
    [InlineData(1.15, 115)]
    public void ToDeviceAmount_converts_currency_to_integer_cents(decimal amount, long expected)
        => Assert.Equal(expected, CashdroClient.ToDeviceAmount(amount));

    [Fact]
    public void BuildUrl_contains_credentials_operation_and_extras()
    {
        using var client = new CashdroClient(Options);
        var url = client.BuildUrl("askOperation", new() { ["operationId"] = "42" });

        Assert.StartsWith("https://192.168.1.50/Cashdro3WS/index.php?", url.ToString());
        Assert.Contains("name=user", url.Query);
        Assert.Contains("password=pass", url.Query);
        Assert.Contains("operation=askOperation", url.Query);
        Assert.Contains("operationId=42", url.Query);
    }

    [Theory]
    [InlineData("""{"response":{"code":1,"data":{"operationId":"1234"}}}""", "1234")]
    [InlineData("""{"response":{"code":1,"data":"1234"}}""", "1234")]
    [InlineData("""{"data":1234}""", "1234")]
    [InlineData("1234", "1234")]
    public void ExtractOperationId_tolerates_response_shapes(string body, string expected)
        => Assert.Equal(expected, CashdroClient.ExtractOperationId(body));

    [Fact]
    public void ParseStatus_reads_state_and_totals()
    {
        var body = """
            {"response":{"code":1,"data":{"operation":{"operationId":"7","state":"F","totalin":1500,"totalout":250}}}}
            """;
        var status = CashdroClient.ParseStatus(body);
        Assert.True(status.IsFinished);
        Assert.Equal(1500, status.TotalIn);
        Assert.Equal(250, status.TotalOut);
    }

    [Fact]
    public void ParseStatus_handles_string_encoded_data()
    {
        // Bazı firmware'ler data alanını string-encoded JSON olarak döndürür.
        var body = """
            {"response":{"code":1,"data":"{\"operation\":{\"state\":\"P\",\"totalin\":0}}"}}
            """;
        var status = CashdroClient.ParseStatus(body);
        Assert.False(status.IsFinished);
        Assert.Equal("P", status.State);
    }

    [Fact]
    public async Task ExecuteSale_polls_until_finished_and_converts_totals()
    {
        var askCount = 0;
        var handler = new ScriptedHandler(request =>
        {
            var query = request.RequestUri!.Query;
            if (query.Contains("operation=startOperation"))
            {
                Assert.Contains("type=4", query);
                Assert.Contains("posid=pos-1", query);
                // parameters={"amount":1250} URL-encoded gitmeli
                Assert.Contains(Uri.EscapeDataString("""{"amount":1250}"""), query);
                return """{"response":{"code":1,"data":{"operationId":"55"}}}""";
            }
            if (query.Contains("operation=acknowledgeOperationId"))
                return """{"response":{"code":1,"data":"ack"}}""";
            if (query.Contains("operation=askOperation"))
            {
                return askCount++ < 2
                    ? """{"response":{"code":1,"data":{"operation":{"state":"P","totalin":0,"totalout":0}}}}"""
                    : """{"response":{"code":1,"data":{"operation":{"state":"F","totalin":1500,"totalout":250}}}}""";
            }
            throw new InvalidOperationException($"Beklenmeyen çağrı: {query}");
        });

        var options = new CashdroClientOptions
        {
            BaseAddress = new Uri("https://192.168.1.50"),
            UserName = "u", Password = "p", PosId = "1", PosUser = "k",
            PollInterval = TimeSpan.FromMilliseconds(1),
        };
        using var client = new CashdroClient(options, new HttpClient(handler));

        var result = await client.ExecuteSaleAsync(12.50m);

        Assert.True(result.Completed);
        Assert.Equal("55", result.OperationId);
        Assert.Equal(15.00m, result.TotalInserted);
        Assert.Equal(2.50m, result.ChangeGiven);
    }

    private sealed class ScriptedHandler(Func<HttpRequestMessage, string> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(respond(request)),
            });
    }
}
