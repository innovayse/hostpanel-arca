using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Infrastructure;

/// <summary>Tests for <see cref="ArcaApiClient"/>: request encoding, answer parsing, and what a failure reveals.</summary>
public class ArcaApiClientTests
{
    /// <summary>An order to register.</summary>
    private static readonly ArcaOrderRegistration Registration = new(
        "INV42-1755850000", 250000, ArcaCurrency.Amd, "https://portal.example.com/result?invoice=42", "Invoice 42", ArcaLanguage.Russian);

    /// <summary>Builds a client over the fake gateway.</summary>
    /// <param name="handler">The fake gateway.</param>
    /// <returns>The client under test.</returns>
    private static ArcaApiClient CreateClient(FakeHttpMessageHandler handler)
    {
        var options = new ArcaClientOptions(new Uri(ArcaSamples.TestGateway), "api-user", TestGateway.Password);
        return new ArcaApiClient(
            new HttpClient(handler), new PluginHttp(TimeProvider.System), options, NullLogger.Instance);
    }

    /// <summary>A registration is a form post that carries the credentials, the amount in minor units and the numeric currency.</summary>
    [Fact]
    public async Task RegisterAsync_PostsTheFormFields()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);

        var order = await CreateClient(handler).RegisterAsync(Registration, CancellationToken.None);

        Assert.Equal(ArcaSamples.OrderId, order.OrderId);
        Assert.Equal(ArcaSamples.FormUrl, order.FormUrl);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        var form = request.Form;
        Assert.Equal("api-user", form["userName"]);
        Assert.Equal(TestGateway.Password, form["password"]);
        Assert.Equal("250000", form["amount"]);
        Assert.Equal("051", form["currency"]);
        Assert.Equal("ru", form["language"]);
        Assert.Equal("https://portal.example.com/result?invoice=42", form["returnUrl"]);
    }

    /// <summary>A registration without a description sends no description field.</summary>
    [Fact]
    public async Task RegisterAsync_WithoutADescription_OmitsTheField()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);

        await CreateClient(handler).RegisterAsync(Registration with { Description = " " }, CancellationToken.None);

        Assert.DoesNotContain("description", handler.Requests[0].Form.Keys);
    }

    /// <summary>A registration answer whose error code is a number is read like one whose code is text.</summary>
    [Fact]
    public async Task RegisterAsync_ReadsANumericErrorCode()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("{\"errorCode\":3,\"errorMessage\":\"Unknown currency\"}");

        var ex = await Assert.ThrowsAsync<ArcaApiException>(() => CreateClient(handler).RegisterAsync(Registration, CancellationToken.None));

        Assert.Contains("gateway error 3", ex.Message);
    }

    /// <summary>The extended status carries the captured and refunded amounts from the amount block, and numbers written as text.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_ReadsTheAmountBlockAndTextNumbers()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(
            "{\"errorCode\":\"0\",\"orderStatus\":\"2\",\"authRefNum\":\"abc\",\"amount\":\"250000\",\"currency\":51,"
            + "\"paymentAmountInfo\":{\"depositedAmount\":250000,\"refundedAmount\":\"1000\"}}");

        var status = await CreateClient(handler).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.True(status.IsSuccess);
        Assert.Equal(2, status.OrderStatus);
        Assert.Equal("abc", status.AuthRefNum);
        Assert.Equal(250000, status.AmountMinor);
        Assert.Equal(250000, status.DepositedMinor);
        Assert.Equal(1000, status.RefundedMinor);
        Assert.Equal("51", status.Currency);
    }

    /// <summary>The action code of the last attempt is read, as a number or as text.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_ReadsTheActionCode()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("{\"errorCode\":\"0\",\"orderStatus\":6,\"actionCode\":\"116\",\"amount\":250000,\"currency\":\"051\"}");

        var status = await CreateClient(handler).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(116, status.ActionCode);
    }

    /// <summary>An answer without any error code is a success for a status read, which is judged by its order status.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_WithoutAnErrorCode_IsASuccess()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("{\"orderStatus\":0}");

        var status = await CreateClient(handler).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.True(status.IsSuccess);
        Assert.Null(status.DepositedMinor);
    }

    /// <summary>Descriptions lose the characters the gateway cannot carry and are cut to its limit.</summary>
    [Fact]
    public void SanitizeDescription_RemovesForbiddenCharactersAndCuts()
    {
        Assert.Equal("a b c", ArcaApiClient.SanitizeDescription("a b%+ c\r\n"));
        Assert.Null(ArcaApiClient.SanitizeDescription("%+\r\n"));
        Assert.Null(ArcaApiClient.SanitizeDescription(null));
        Assert.Equal(99, ArcaApiClient.SanitizeDescription(new string('x', 300))!.Length);
    }

    /// <summary>A cut never splits a surrogate pair.</summary>
    [Fact]
    public void SanitizeDescription_NeverSplitsASurrogatePair()
    {
        var text = new string('x', 98) + "\U0001F600" + "tail";

        var cleaned = ArcaApiClient.SanitizeDescription(text)!;

        Assert.Equal(98, cleaned.Length);
        Assert.DoesNotContain(cleaned, c => char.IsSurrogate(c));
    }

    /// <summary>A redirect is refused, because it would carry the credentials to another address.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_WhenRedirected_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueRedirect(HttpStatusCode.TemporaryRedirect, "https://evil.example.com/payment/rest/getOrderStatusExtended.do");

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(handler).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
        Assert.DoesNotContain("evil.example.com", ex.Message);
    }

    /// <summary>An answer that came from another address than the one posted to is refused.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_WhenAnsweredFromAnotherAddress_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueFollowedRedirect(ArcaSamples.Status(2), new Uri("https://evil.example.com/x"));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(handler).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
    }

    /// <summary>A body that is not JSON reports the HTTP status, and a JSON value that is not an object is refused.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_WhenTheBodyIsNotAJsonObject_Throws()
    {
        var html = new FakeHttpMessageHandler();
        html.EnqueueText("<html>502 Bad Gateway</html>", HttpStatusCode.BadGateway);
        var array = new FakeHttpMessageHandler();
        array.EnqueueJson("[1,2]");

        var notJson = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(html).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));
        var notObject = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(array).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Contains("502", notJson.Message);
        Assert.DoesNotContain("Bad Gateway", notJson.Message);
        Assert.Equal(ArcaFailureKind.Transport, notObject.Kind);
    }

    /// <summary>A connection failure and the client's own timeout are transport failures that keep the original exception.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_WhenTheCallFailsOrTimesOut_ThrowsATransportFailure()
    {
        var dropped = new FakeHttpMessageHandler();
        dropped.EnqueueFailure(new HttpRequestException("reset"));
        var timedOut = new FakeHttpMessageHandler();
        timedOut.EnqueueFailure(new TaskCanceledException("timeout"));

        var first = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(dropped).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));
        var second = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(timedOut).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, first.Kind);
        var fault = Assert.IsType<PluginHttpException>(first.InnerException);
        Assert.Equal(PluginHttpFault.Transport, fault.Fault);
        Assert.DoesNotContain("reset", first.Message);
        Assert.Equal(ArcaFailureKind.Transport, second.Kind);
    }

    /// <summary>An answer larger than the limit is refused as a transport failure, without reading it.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_OnAnOversizedAnswer_ThrowsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(new string('x', (1024 * 1024) + 1));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(handler).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
        var fault = Assert.IsType<PluginHttpException>(ex.InnerException);
        Assert.Equal(PluginHttpFault.TooLarge, fault.Fault);
    }

    /// <summary>
    /// The client the host gives a plugin returns a redirect answer as it is: the contract the redirect refusal of
    /// this plugin relies on.
    /// </summary>
    /// <returns>A task that completes when the contract check passed.</returns>
    [Fact]
    public Task HostClient_DoesNotFollowARedirect()
    {
        return PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>A cancellation the caller asked for is not turned into a gateway failure.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_WhenTheCallerCancels_PropagatesTheCancellation()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(new FakeHttpMessageHandler()).GetOrderStatusAsync(ArcaSamples.OrderId, source.Token));
    }

    /// <summary>The options print without the password.</summary>
    [Fact]
    public void ClientOptions_ToString_OmitsThePassword()
    {
        var text = new ArcaClientOptions(new Uri(ArcaSamples.TestGateway), "api-user", TestGateway.Password).ToString();

        Assert.DoesNotContain(TestGateway.Password, text);
        Assert.Contains("api-user", text);
    }
}
