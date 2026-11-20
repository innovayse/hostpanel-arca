using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Infrastructure;

/// <summary>Tests for the client's saved card operations and for the status reads they rely on.</summary>
public class ArcaApiClientBindingTests
{
    /// <summary>Builds a client over the fake gateway.</summary>
    /// <param name="handler">The fake gateway.</param>
    /// <returns>The client under test.</returns>
    private static ArcaApiClient CreateClient(FakeHttpMessageHandler handler)
    {
        return new ArcaApiClient(
            new HttpClient(handler),
            new PluginHttp(TimeProvider.System),
            new ArcaClientOptions(new Uri(ArcaSamples.TestGateway), "api-user", TestGateway.Password),
            NullLogger.Instance);
    }

    /// <summary>The list names the client and is read member by member; an entry with no binding id is skipped.</summary>
    [Fact]
    public async Task GetBindingsAsync_ReadsTheSavedCards()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(
            """{"errorCode":"0","bindings":[{"bindingId":"b-1","maskedPan":"411111**1111","expiryDate":"203012"},{"maskedPan":"x"}]}""");

        var bindings = await CreateClient(handler).GetBindingsAsync("client-7", CancellationToken.None);

        Assert.Equal(new ArcaBinding("b-1", "411111**1111", "203012"), Assert.Single(bindings));
        Assert.Equal("client-7", handler.Requests[0].Form["clientId"]);
    }

    /// <summary>An answer with no list is an empty list, not a failure.</summary>
    [Fact]
    public async Task GetBindingsAsync_WithoutAList_IsEmpty()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("""{"errorCode":"0"}""");

        Assert.Empty(await CreateClient(handler).GetBindingsAsync("client-7", CancellationToken.None));
    }

    /// <summary>A refused list throws with the code and without the gateway's text.</summary>
    [Fact]
    public async Task GetBindingsAsync_WhenRefused_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(5));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => CreateClient(handler).GetBindingsAsync("client-7", CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Gateway, ex.Kind);
        Assert.DoesNotContain("must not leak", ex.Message);
    }

    /// <summary>Removing a card names its binding id and needs an explicit success code.</summary>
    [Fact]
    public async Task UnbindCardAsync_SendsTheBindingIdAndRequiresSuccess()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Accepted);
        handler.EnqueueJson("{}");
        var client = CreateClient(handler);

        await client.UnbindCardAsync("b-1", CancellationToken.None);
        await Assert.ThrowsAsync<ArcaApiException>(() => client.UnbindCardAsync("b-1", CancellationToken.None));

        Assert.EndsWith("unBindCard.do", handler.Requests[0].Uri.AbsoluteUri);
        Assert.Equal("b-1", handler.Requests[0].Form["bindingId"]);
    }

    /// <summary>Paying an order with a card names the order as <c>mdOrder</c> and the binding.</summary>
    [Fact]
    public async Task PayWithBindingAsync_SendsTheOrderAndTheBinding()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("""{"errorCode":"0"}""");

        var payment = await CreateClient(handler).PayWithBindingAsync(ArcaSamples.OrderId, "b-1", CancellationToken.None);

        Assert.True(payment.IsAccepted);
        var form = handler.Requests[0].Form;
        Assert.Equal(ArcaSamples.OrderId, form["mdOrder"]);
        Assert.Equal("b-1", form["bindingId"]);
        Assert.Equal("api-user", form["userName"]);
    }

    /// <summary>A refusal and a 3-D Secure step are answers, not exceptions, and neither counts as accepted.</summary>
    [Fact]
    public async Task PayWithBindingAsync_ReadsARefusalAndAnAuthenticationStep()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(7));
        handler.EnqueueJson("""{"errorCode":"0","acsUrl":"https://acs.example/3ds"}""");
        var client = CreateClient(handler);

        var refused = await client.PayWithBindingAsync(ArcaSamples.OrderId, "b-1", CancellationToken.None);
        var challenged = await client.PayWithBindingAsync(ArcaSamples.OrderId, "b-1", CancellationToken.None);

        Assert.Equal(new ArcaBindingPayment(7, false), refused);
        Assert.False(refused.IsAccepted);
        Assert.True(challenged.RequiresAuthentication);
        Assert.False(challenged.IsAccepted);
        Assert.True(challenged.NeedsPayer);
        Assert.False(refused.NeedsPayer);
    }

    /// <summary>A status can be read by the merchant's order number.</summary>
    [Fact]
    public async Task GetOrderStatusByNumberAsync_SendsTheOrderNumber()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000));

        var status = await CreateClient(handler).GetOrderStatusByNumberAsync("k0123", CancellationToken.None);

        Assert.Equal(250000L, status.DepositedMinor);
        var form = handler.Requests[0].Form;
        Assert.Equal("k0123", form["orderNumber"]);
        Assert.False(form.ContainsKey("orderId"));
    }

    /// <summary>The saved card of a payment is read from the binding and card blocks.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_ReadsTheBindingAndCardBlocks()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(
            """{"errorCode":"0","orderStatus":2,"bindingInfo":{"bindingId":"b-1"},"cardAuthInfo":{"maskedPan":"411111**1111","expiration":"203012"}}""");

        var status = await CreateClient(handler).GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal("b-1", status.BindingId);
        Assert.Equal("411111**1111", status.MaskedPan);
        Assert.Equal("203012", status.Expiration);
    }

    /// <summary>An unknown order is data, and any other error code is a refusal of the question that throws.</summary>
    [Fact]
    public async Task GetOrderStatusAsync_ReturnsAnUnknownOrderAndThrowsOnAnyOtherErrorCode()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));
        handler.EnqueueJson(ArcaSamples.Error(5));
        var client = CreateClient(handler);

        var unknown = await client.GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => client.GetOrderStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.True(unknown.IsUnknownOrder);
        Assert.Equal(ArcaFailureKind.Gateway, ex.Kind);
        Assert.DoesNotContain("must not leak", ex.Message);
    }

    /// <summary>An order registered for a client names the client id, and one registered without does not.</summary>
    [Fact]
    public async Task RegisterAsync_SendsTheClientIdOnlyWhenGiven()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);
        handler.EnqueueJson(ArcaSamples.Registered);
        var client = CreateClient(handler);
        var order = new ArcaOrderRegistration(
            "INV1-1", 100, ArcaCurrency.Amd, "https://portal.example/r", null, ArcaLanguage.English);

        await client.RegisterAsync(order with { ClientId = "client-7" }, CancellationToken.None);
        await client.RegisterAsync(order, CancellationToken.None);

        Assert.Equal("client-7", handler.Requests[0].Form["clientId"]);
        Assert.False(handler.Requests[1].Form.ContainsKey("clientId"));
    }
}
