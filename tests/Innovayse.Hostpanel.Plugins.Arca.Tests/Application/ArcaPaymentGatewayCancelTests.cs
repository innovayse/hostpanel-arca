using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for cancelling an unsettled payment: the order is read, reversed when it can be, and a repeat never fails.</summary>
public class ArcaPaymentGatewayCancelTests
{
    /// <summary>A registered order is reversed through the reverse operation.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenRegistered_ReversesIt()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));
        handler.EnqueueJson(ArcaSamples.Accepted);

        var result = await TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        Assert.Equal(ArcaSamples.OrderId, result.GatewayReference);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/reverse.do", handler.Requests[1].Uri.AbsoluteUri);
        Assert.Equal(ArcaSamples.OrderId, handler.Requests[1].Form["orderId"]);
    }

    /// <summary>A held amount is reversed too.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenPreAuthorized_ReversesIt()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(1));
        handler.EnqueueJson(ArcaSamples.Accepted);

        var result = await TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
    }

    /// <summary>An order already reversed is a repeat: nothing is sent and it does not fail.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenAlreadyReversed_SendsNothing()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(3));

        var result = await TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.Single(handler.Requests);
    }

    /// <summary>Money already taken, returned or refused by the issuer cannot be reversed, and nothing is sent.</summary>
    /// <param name="orderStatus">The order status number.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public async Task CancelPaymentAsync_WhenSettled_IsNotCancellable(int orderStatus)
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(orderStatus));

        var result = await TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.Null(result.GatewayReference);
        Assert.Single(handler.Requests);
    }

    /// <summary>An order the gateway does not know has nothing to void.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenTheOrderIsUnknown_IsNotCancellable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));

        var result = await TestGateway.Create(handler).CancelPaymentAsync("nope", CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
    }

    /// <summary>A refused reversal of an order that was reversed in the meantime reads as already cancelled.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenRefusedButNowReversed_IsAlreadyCancelled()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));
        handler.EnqueueJson(ArcaSamples.Error(5));
        handler.EnqueueJson(ArcaSamples.Status(3));

        var result = await TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
    }

    /// <summary>A refused reversal of an order that is not reversed reads as not cancellable.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenRefusedAndNotReversed_IsNotCancellable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));
        handler.EnqueueJson(ArcaSamples.Error(5));
        handler.EnqueueJson(ArcaSamples.Status(2));

        var result = await TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
    }

    /// <summary>A reversal that fails on the transport leaves the outcome unknown, so it throws.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenTheReversalFailsOnTheTransport_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));
        handler.EnqueueFailure(new HttpRequestException("connection reset"));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
    }

    /// <summary>A blank order id is refused before the gateway is called.</summary>
    [Fact]
    public async Task CancelPaymentAsync_RefusesABlankOrderId()
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAsync<ArgumentException>(
            () => TestGateway.Create(handler).CancelPaymentAsync(" ", CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    /// <summary>A refused reversal of an order that is still open is reported as the refusal, because the cause is not known.</summary>
    /// <param name="orderStatus">The order status number the re-read answers.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public async Task CancelPaymentAsync_WhenRefusedAndStillOpen_RethrowsTheRefusal(int orderStatus)
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));
        handler.EnqueueJson(ArcaSamples.Error(5));
        handler.EnqueueJson(ArcaSamples.Status(orderStatus));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Gateway, ex.Kind);
        Assert.Contains("gateway error 5", ex.Message);
    }

    /// <summary>A refused reversal of an order the gateway no longer knows is not cancellable.</summary>
    [Fact]
    public async Task CancelPaymentAsync_WhenRefusedAndNowUnknown_IsNotCancellable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));
        handler.EnqueueJson(ArcaSamples.Error(5));
        handler.EnqueueJson(ArcaSamples.Error(6));

        var result = await TestGateway.Create(handler).CancelPaymentAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
    }
}
