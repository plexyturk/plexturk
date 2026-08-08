using System.Net;
using System.Text.Json;
using Cashmatic.Client;
using Xunit;

namespace Cashmatic.Client.Tests;

public class CashmaticClientTests
{
    [Theory]
    [InlineData(12.50, 1250)]
    [InlineData(0.01, 1)]
    [InlineData(1.15, 115)]
    [InlineData(100, 10000)]
    public void ToDeviceAmount_converts_currency_to_integer_cents(decimal amount, long expected)
        => Assert.Equal(expected, CashmaticClient.ToDeviceAmount(amount));

    [Fact]
    public void ParseEnvelope_returns_data_on_success()
    {
        var data = CashmaticClient.ParseEnvelope("""{"code":0,"message":"","data":{"token":"abc"}}""");
        Assert.Equal("abc", data.GetProperty("token").GetString());
    }

    [Fact]
    public void ParseEnvelope_throws_with_message_on_error_code()
    {
        var ex = Assert.Throws<CashmaticException>(() =>
            CashmaticClient.ParseEnvelope("""{"code":102,"message":"invalid credentials"}"""));
        Assert.Equal("invalid credentials", ex.Message);
        Assert.Equal(102, ex.ApiCode);
    }

    [Fact]
    public void ParseEnvelope_throws_on_invalid_json()
        => Assert.Throws<CashmaticException>(() => CashmaticClient.ParseEnvelope("<html>oops</html>"));

    [Fact]
    public async Task Pay_logs_in_polls_until_idle_and_reads_last_transaction()
    {
        var calls = new List<string>();
        var pollCount = 0;
        var handler = new ScriptedHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            calls.Add(path);
            switch (path)
            {
                case CashmaticClient.Endpoints.Login:
                    return ("""{"code":0,"data":{"token":"tok-1"}}""", HttpStatusCode.OK);
                case CashmaticClient.Endpoints.StartPayment:
                    Assert.Equal("Bearer tok-1", request.Headers.Authorization!.ToString());
                    return ("""{"code":0,"data":{}}""", HttpStatusCode.OK);
                case CashmaticClient.Endpoints.ActiveTransaction:
                    return pollCount++ < 2
                        ? ("""{"code":0,"data":{"operation":"payment","inserted":500,"dispensed":0}}""", HttpStatusCode.OK)
                        : ("""{"code":0,"data":{"operation":"idle","inserted":0,"dispensed":0}}""", HttpStatusCode.OK);
                case CashmaticClient.Endpoints.LastTransaction:
                    return ("""{"code":0,"data":{"inserted":1500,"dispensed":250,"notDispensed":0}}""", HttpStatusCode.OK);
                default:
                    throw new InvalidOperationException($"Beklenmeyen çağrı: {path}");
            }
        });

        using var client = NewClient(handler);
        var result = await client.PayAsync(12.50m, "TEST-1");

        Assert.True(result.Completed);
        Assert.Equal(15.00m, result.Inserted);
        Assert.Equal(2.50m, result.Dispensed);
        Assert.Equal(0m, result.NotDispensed);
        // RenewToken atlanmalı (henüz token yok), doğrudan Login gelmeli
        Assert.Equal(CashmaticClient.Endpoints.Login, calls[0]);
        Assert.Equal(CashmaticClient.Endpoints.StartPayment, calls[1]);
    }

    [Fact]
    public async Task Expired_token_during_polling_triggers_relogin_and_continues()
    {
        var loginCount = 0;
        var unauthorizedSent = false;
        var handler = new ScriptedHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            switch (path)
            {
                case CashmaticClient.Endpoints.Login:
                    loginCount++;
                    return ("{\"code\":0,\"data\":{\"token\":\"tok-" + loginCount + "\"}}", HttpStatusCode.OK);
                case CashmaticClient.Endpoints.RenewToken:
                    return ("""{"code":1,"message":"expired"}""", HttpStatusCode.OK);
                case CashmaticClient.Endpoints.StartPayment:
                    return ("""{"code":0,"data":{}}""", HttpStatusCode.OK);
                case CashmaticClient.Endpoints.ActiveTransaction when !unauthorizedSent:
                    unauthorizedSent = true;
                    return ("", HttpStatusCode.Unauthorized);
                case CashmaticClient.Endpoints.ActiveTransaction:
                    Assert.Equal("Bearer tok-2", request.Headers.Authorization!.ToString());
                    return ("""{"code":0,"data":{"operation":"idle"}}""", HttpStatusCode.OK);
                case CashmaticClient.Endpoints.LastTransaction:
                    return ("""{"code":0,"data":{"inserted":1250,"dispensed":0,"notDispensed":0}}""", HttpStatusCode.OK);
                default:
                    throw new InvalidOperationException($"Beklenmeyen çağrı: {path}");
            }
        });

        using var client = NewClient(handler);
        var result = await client.PayAsync(12.50m, "TEST-2");

        Assert.True(result.Completed);
        Assert.Equal(2, loginCount); // ilk login + 401 sonrası yeniden login
    }

    [Fact]
    public async Task Api_error_code_bubbles_up_as_exception()
    {
        var handler = new ScriptedHandler(request =>
            request.RequestUri!.AbsolutePath == CashmaticClient.Endpoints.Login
                ? ("""{"code":102,"message":"invalid credentials"}""", HttpStatusCode.OK)
                : throw new InvalidOperationException());

        using var client = NewClient(handler);
        var ex = await Assert.ThrowsAsync<CashmaticException>(() => client.PayAsync(10m, "TEST-3"));
        Assert.Equal("invalid credentials", ex.Message);
    }

    private static CashmaticClient NewClient(HttpMessageHandler handler) =>
        new(new CashmaticClientOptions
        {
            Host = "192.168.1.70",
            Username = "u",
            Password = "p",
            PollInterval = TimeSpan.FromMilliseconds(1),
        }, new HttpClient(handler));

    private sealed class ScriptedHandler(Func<HttpRequestMessage, (string Body, HttpStatusCode Status)> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (body, status) = respond(request);
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body),
            });
        }
    }
}
