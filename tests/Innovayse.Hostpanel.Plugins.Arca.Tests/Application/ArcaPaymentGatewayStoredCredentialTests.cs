using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.Arca.Application;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for the stored card operations: listing, removing, charging and finding a charge.</summary>
public class ArcaPaymentGatewayStoredCredentialTests
{
    /// <summary>The answer of <c>getBindings.do</c> with two saved cards of the client.</summary>
    private const string Bindings =
        """
        {"errorCode":"0","bindings":[
          {"bindingId":"bind-1","maskedPan":"411111**1111","expiryDate":"203012"},
          {"bindingId":"bind-2","maskedPan":"550000**2222","expiryDate":"203111"}]}
        """;

    /// <summary>The answer of <c>paymentOrderBinding.do</c> that accepted the payment.</summary>
    private const string PaymentAccepted = """{"errorCode":"0"}""";

    /// <summary>Builds the instruction of a stored charge of 2500.00.</summary>
    /// <param name="key">The idempotency key.</param>
    /// <param name="methodRef">The card to charge.</param>
    /// <param name="returnUrl">The return address.</param>
    /// <returns>The instruction.</returns>
    private static StoredChargeInstruction Charge(
        string key = "key-1", string methodRef = "bind-1", string? returnUrl = "https://portal.example/return")
    {
        return new StoredChargeInstruction("client-7", methodRef, 250000, "051", "INV-7", key, returnUrl);
    }

    /// <summary>The gateway is the optional stored credential capability the host looks for.</summary>
    [Fact]
    public void Gateway_ImplementsTheStoredCredentialCapability()
    {
        Assert.IsAssignableFrom<IStoredCredentialPlugin>(TestGateway.Create(new FakeHttpMessageHandler()));
    }

    /// <summary>The customer is the client id derived from the client reference, with no call to the gateway.</summary>
    [Fact]
    public async Task EnsureCustomerAsync_AnswersTheClientReferenceWithoutCallingTheGateway()
    {
        var handler = new FakeHttpMessageHandler();

        var customer = await TestGateway.Create(handler).EnsureCustomerAsync(
            new CredentialCustomerContext("client-7", null, null), CancellationToken.None);

        Assert.Equal("client-7", customer.CustomerRef);
        Assert.Empty(handler.Requests);
    }

    /// <summary>A card cannot be saved on its own, so starting a save is refused.</summary>
    [Fact]
    public async Task BeginSaveMethodAsync_IsNotSupported()
    {
        var gateway = TestGateway.Create(new FakeHttpMessageHandler());

        await Assert.ThrowsAsync<NotSupportedException>(
            () => gateway.BeginSaveMethodAsync(new SaveMethodContext("client-7", "https://portal.example/r"), CancellationToken.None));
    }

    /// <summary>Completing any session answers "not saved" and never throws, the same on every call.</summary>
    [Fact]
    public async Task CompleteSaveMethodAsync_AnswersNotSavedIdempotently()
    {
        var gateway = TestGateway.Create(new FakeHttpMessageHandler());

        var result = await StoredCredentialContract.AssertCompleteSaveMethodIsIdempotentAsync(
            gateway, "any-session", 3, CancellationToken.None);

        Assert.False(result.Saved);
        Assert.Null(result.Method);
    }

    /// <summary>The client's saved cards are listed live, the first flagged as the default.</summary>
    [Fact]
    public async Task ListMethodsAsync_ListsTheSavedCards()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(Bindings);

        var methods = await TestGateway.Create(handler).ListMethodsAsync("client-7", CancellationToken.None);

        Assert.Equal(2, methods.Count);
        Assert.Equal("bind-1", methods[0].MethodRef);
        Assert.Equal("1111", methods[0].Last4);
        Assert.Equal(2030, methods[0].ExpiryYear);
        Assert.True(methods[0].IsDefault);
        Assert.False(methods[1].IsDefault);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/getBindings.do", request.Uri.AbsoluteUri);
        Assert.Equal("client-7", request.Form["clientId"]);
    }

    /// <summary>A refused list throws and never reads as "no cards".</summary>
    [Fact]
    public async Task ListMethodsAsync_WhenTheGatewayRefuses_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(5));

        await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).ListMethodsAsync("client-7", CancellationToken.None));
    }

    /// <summary>Removing a card of the client first checks it is theirs, then removes it by its binding id.</summary>
    [Fact]
    public async Task RemoveMethodAsync_RemovesTheClientsCard()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(Bindings);
        handler.EnqueueJson(ArcaSamples.Accepted);

        await TestGateway.Create(handler).RemoveMethodAsync("client-7", "bind-2", CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/unBindCard.do", handler.Requests[1].Uri.AbsoluteUri);
        Assert.Equal("bind-2", handler.Requests[1].Form["bindingId"]);
    }

    /// <summary>A card that is not the client's own is never removed, because the gateway call takes the binding id alone.</summary>
    [Fact]
    public async Task RemoveMethodAsync_WithAnotherClientsCard_ThrowsWithoutRemovingIt()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(Bindings);

        await Assert.ThrowsAsync<ArgumentException>(
            () => TestGateway.Create(handler).RemoveMethodAsync("client-7", "bind-other", CancellationToken.None));

        Assert.Single(handler.Requests);
    }

    /// <summary>Making one of the client's cards the default sends nothing but the ownership check.</summary>
    [Fact]
    public async Task SetDefaultMethodAsync_WithTheClientsCard_Succeeds()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(Bindings);

        await TestGateway.Create(handler).SetDefaultMethodAsync("client-7", "bind-2", CancellationToken.None);

        Assert.Single(handler.Requests);
    }

    /// <summary>
    /// A new charge checks the card is the client's, asks whether the key's order exists, registers the order for the
    /// client, pays it with the card and reads it, then reports the money the gateway took.
    /// </summary>
    [Fact]
    public async Task ChargeAsync_WhenTheGatewayDeposits_Succeeds()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));
        handler.EnqueueJson(Bindings);
        handler.EnqueueJson(ArcaSamples.Registered);
        handler.EnqueueJson(PaymentAccepted);
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000));

        var result = await TestGateway.Create(handler).ChargeAsync(Charge(), CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.Equal("ref-1", result.TransactionId);
        Assert.Equal(250000L, result.AmountMinor);
        Assert.Equal("051", result.Currency);
        Assert.Equal(5, handler.Requests.Count);
        var lookup = handler.Requests[0];
        Assert.EndsWith("getOrderStatusExtended.do", lookup.Uri.AbsoluteUri);
        var orderNumber = lookup.Form["orderNumber"];
        var register = handler.Requests[2];
        Assert.EndsWith("register.do", register.Uri.AbsoluteUri);
        Assert.Equal(orderNumber, register.Form["orderNumber"]);
        Assert.Equal("client-7", register.Form["clientId"]);
        Assert.Equal("250000", register.Form["amount"]);
        var payment = handler.Requests[3];
        Assert.EndsWith("paymentOrderBinding.do", payment.Uri.AbsoluteUri);
        Assert.Equal(ArcaSamples.OrderId, payment.Form["mdOrder"]);
        Assert.Equal("bind-1", payment.Form["bindingId"]);
    }

    /// <summary>
    /// A repeat of a key that already charged answers that charge and never registers or pays a second order, even when the
    /// card was removed since, so the card list is not read.
    /// </summary>
    [Fact]
    public async Task ChargeAsync_WhenTheKeyAlreadyCharged_AnswersTheEarlierChargeWithoutChargingAgain()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000));

        var result = await TestGateway.Create(handler).ChargeAsync(Charge(methodRef: "bind-removed"), CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.Single(handler.Requests);
        Assert.EndsWith("getOrderStatusExtended.do", handler.Requests[0].Uri.AbsoluteUri);
    }

    /// <summary>A charge the gateway has not settled is pending, never paid.</summary>
    [Fact]
    public async Task ChargeAsync_WhenTheGatewayHasNotSettled_IsPending()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));
        handler.EnqueueJson(Bindings);
        handler.EnqueueJson(ArcaSamples.Registered);
        handler.EnqueueJson(PaymentAccepted);
        handler.EnqueueJson(ArcaSamples.Status(0));

        var result = await TestGateway.Create(handler).ChargeAsync(Charge(), CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Pending, result.Outcome);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A card the issuer declines is a declined result, not an exception.</summary>
    [Fact]
    public async Task ChargeAsync_WhenTheIssuerDeclines_IsDeclined()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));
        handler.EnqueueJson(Bindings);
        handler.EnqueueJson(ArcaSamples.Registered);
        handler.EnqueueJson(PaymentAccepted);
        handler.EnqueueJson(ArcaSamples.Status(6));

        var result = await TestGateway.Create(handler).ChargeAsync(Charge(), CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
    }

    /// <summary>A refusal of the payment is a declined result that logs the code but no gateway text.</summary>
    [Fact]
    public async Task ChargeAsync_WhenThePaymentIsRefused_IsDeclinedAndLogsNoGatewayText()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));
        handler.EnqueueJson(Bindings);
        handler.EnqueueJson(ArcaSamples.Registered);
        handler.EnqueueJson(ArcaSamples.Error(7));
        var log = new RecordingLogger<ArcaPaymentGateway>();

        var result = await TestGateway.Create(handler, logger: log).ChargeAsync(Charge(), CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
        Assert.Equal(4, handler.Requests.Count);
        Assert.Contains(log.Messages, m => m.Contains("error code 7", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Messages, m => m.Contains("must not leak", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Messages, m => m.Contains("bind-1", StringComparison.Ordinal));
    }

    /// <summary>
    /// A charge that needs the payer to authenticate answers the action required outcome with the order's payment page,
    /// without reading the order.
    /// </summary>
    [Fact]
    public async Task ChargeAsync_WhenTheGatewayAsksForAuthentication_AnswersActionRequiredWithThePaymentPage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));
        handler.EnqueueJson(Bindings);
        handler.EnqueueJson(ArcaSamples.Registered);
        handler.EnqueueJson("""{"errorCode":"0","acsUrl":"https://acs.example/3ds","paReq":"x"}""");

        var result = await TestGateway.Create(handler).ChargeAsync(Charge(), CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.ActionRequired, result.Outcome);
        Assert.Equal(ArcaSamples.FormUrl, result.ActionUrl);
        Assert.Equal(4, handler.Requests.Count);
    }

    /// <summary>A card that is not the client's own is refused before an order is registered.</summary>
    [Fact]
    public async Task ChargeAsync_WithAnotherClientsCard_ThrowsBeforeRegisteringAnOrder()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));
        handler.EnqueueJson(Bindings);

        await Assert.ThrowsAsync<ArgumentException>(
            () => TestGateway.Create(handler).ChargeAsync(Charge(methodRef: "bind-other"), CancellationToken.None));

        Assert.Equal(2, handler.Requests.Count);
    }

    /// <summary>
    /// A charge with no return address, which the host sends when it has no public origin, is declined and logged before the
    /// gateway is called, because registering an order needs one.
    /// </summary>
    [Fact]
    public async Task ChargeAsync_WithNoReturnAddress_IsDeclinedBeforeCallingTheGateway()
    {
        var handler = new FakeHttpMessageHandler();
        var log = new RecordingLogger<ArcaPaymentGateway>();

        var result = await TestGateway.Create(handler, logger: log).ChargeAsync(
            Charge(returnUrl: null), CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
        Assert.Empty(handler.Requests);
        Assert.Contains(log.Messages, m => m.Contains("no return address", StringComparison.Ordinal));
    }

    /// <summary>A return address that is not absolute https, and a currency the plugin does not offer, are refused before the gateway is called.</summary>
    [Fact]
    public async Task ChargeAsync_WithAnUnusableReturnAddressOrCurrency_ThrowsBeforeCallingTheGateway()
    {
        var handler = new FakeHttpMessageHandler();
        var gateway = TestGateway.Create(handler);

        await Assert.ThrowsAsync<ArgumentException>(
            () => gateway.ChargeAsync(Charge(returnUrl: "http://portal.example/return"), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => gateway.ChargeAsync(Charge() with { Currency = "999" }, CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    /// <summary>A transport failure leaves the outcome unknown and is thrown.</summary>
    [Fact]
    public async Task ChargeAsync_WhenTheGatewayIsUnreachable_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueFailure(new HttpRequestException("down"));

        await Assert.ThrowsAnyAsync<Exception>(
            () => TestGateway.Create(handler).ChargeAsync(Charge(), CancellationToken.None));
    }

    /// <summary>A key the gateway has no order for is reported as not found.</summary>
    [Fact]
    public async Task FindChargeAsync_WhenTheGatewayKnowsNoOrder_IsNotFound()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));

        var lookup = await TestGateway.Create(handler).FindChargeAsync("client-7", "key-1", CancellationToken.None);

        Assert.False(lookup.Found);
        Assert.Null(lookup.Outcome);
    }

    /// <summary>A key whose order exists is reported with the state of that order.</summary>
    [Fact]
    public async Task FindChargeAsync_WhenTheOrderExists_ReportsItsOutcome()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000));

        var lookup = await TestGateway.Create(handler).FindChargeAsync("client-7", "key-1", CancellationToken.None);

        Assert.True(lookup.Found);
        Assert.Equal(StoredChargeOutcome.Succeeded, lookup.Outcome);
        Assert.Equal(250000L, lookup.AmountMinor);
        Assert.StartsWith("k", handler.Requests[0].Form["orderNumber"], StringComparison.Ordinal);
    }
}
