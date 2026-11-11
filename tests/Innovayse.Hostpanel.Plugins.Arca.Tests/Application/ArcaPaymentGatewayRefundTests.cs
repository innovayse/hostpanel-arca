using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for refunds: they are sent once, and a retry of the same refund is recognised.</summary>
public class ArcaPaymentGatewayRefundTests
{
    /// <summary>Builds a refund instruction for the sample order.</summary>
    /// <param name="amountMinor">The amount to refund in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host already recorded as refunded.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Refund(long amountMinor, long alreadyRefundedMinor = 0)
    {
        return new RefundInstruction(ArcaSamples.OrderId, amountMinor, "refund-1", alreadyRefundedMinor);
    }

    /// <summary>A refund of an order with nothing refunded yet reads the status, then sends the amount in minor units, and answers the order id.</summary>
    [Fact]
    public async Task RefundAsync_WhenNothingWasRefunded_SendsTheRefund()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000, refunded: 0));
        handler.EnqueueJson(ArcaSamples.Accepted);

        var reference = await TestGateway.Create(handler).RefundAsync(Refund(100000), CancellationToken.None);

        Assert.Equal(ArcaSamples.OrderId, reference);
        Assert.Equal(2, handler.Requests.Count);
        var refund = handler.Requests[1];
        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/refund.do", refund.Uri.AbsoluteUri);
        Assert.Equal(ArcaSamples.OrderId, refund.Form["orderId"]);
        Assert.Equal("100000", refund.Form["amount"]);
    }

    /// <summary>A retry whose first attempt already landed sends nothing and answers the same reference.</summary>
    [Fact]
    public async Task RefundAsync_WhenTheTotalCoversThisRefund_SendsNothing()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000, refunded: 100000));

        var reference = await TestGateway.Create(handler).RefundAsync(Refund(100000), CancellationToken.None);

        Assert.Equal(ArcaSamples.OrderId, reference);
        Assert.Single(handler.Requests);
    }

    /// <summary>A second, smaller partial refund is told apart from a retry of the first.</summary>
    [Fact]
    public async Task RefundAsync_ASecondPartialRefund_IsSent()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000, refunded: 100000));
        handler.EnqueueJson(ArcaSamples.Accepted);

        await TestGateway.Create(handler).RefundAsync(Refund(50000, alreadyRefundedMinor: 100000), CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("50000", handler.Requests[1].Form["amount"]);
    }

    /// <summary>A fully refunded order that reports no amount block counts as refunded in full.</summary>
    [Fact]
    public async Task RefundAsync_WhenTheOrderIsRefundedInFullWithoutAnAmountBlock_SendsNothing()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(4, amount: 250000));

        await TestGateway.Create(handler).RefundAsync(Refund(250000), CancellationToken.None);

        Assert.Single(handler.Requests);
    }

    /// <summary>An unknown order has nothing to refund and nothing is sent.</summary>
    [Fact]
    public async Task RefundAsync_WhenTheOrderIsUnknown_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));

        await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).RefundAsync(Refund(100000), CancellationToken.None));

        Assert.Single(handler.Requests);
    }

    /// <summary>A status that cannot be read refunds nothing.</summary>
    [Fact]
    public async Task RefundAsync_WhenTheStatusIsRefused_RefundsNothing()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(7));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).RefundAsync(Refund(100000), CancellationToken.None));

        Assert.Contains("gateway error 7", ex.Message);
        Assert.Single(handler.Requests);
    }

    /// <summary>A refusal of the refund itself throws with the code.</summary>
    [Fact]
    public async Task RefundAsync_WhenTheGatewayRefusesTheRefund_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000, refunded: 0));
        handler.EnqueueJson(ArcaSamples.Error(5));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).RefundAsync(Refund(100000), CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Gateway, ex.Kind);
        Assert.Contains("gateway error 5", ex.Message);
    }

    /// <summary>An answer with no error code is not an accepted refund.</summary>
    [Fact]
    public async Task RefundAsync_WhenTheAnswerHasNoErrorCode_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000, refunded: 0));
        handler.EnqueueJson("{}");

        await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).RefundAsync(Refund(100000), CancellationToken.None));
    }

    /// <summary>A zero or negative amount, and a negative earlier total, are refused before anything is sent.</summary>
    /// <param name="amountMinor">The amount.</param>
    /// <param name="alreadyRefundedMinor">The earlier total.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    [InlineData(100, -1)]
    public async Task RefundAsync_RefusesInvalidAmounts(long amountMinor, long alreadyRefundedMinor)
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => TestGateway.Create(handler).RefundAsync(Refund(amountMinor, alreadyRefundedMinor), CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    /// <summary>The overload without a refund id sends the refund directly, as it cannot tell a retry.</summary>
    [Fact]
    public async Task RefundAsync_WithoutARefundId_SendsTheRefundDirectly()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Accepted);

        var reference = await TestGateway.Create(handler).RefundAsync(ArcaSamples.OrderId, 5000, CancellationToken.None);

        Assert.Equal(ArcaSamples.OrderId, reference);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("5000", request.Form["amount"]);
    }

    /// <summary>A status answer that says nothing about the order, or a gateway fault with no error code, refunds nothing.</summary>
    /// <param name="body">The JSON body of the status answer.</param>
    /// <param name="status">The HTTP status of the status answer.</param>
    [Theory]
    [InlineData("{}", HttpStatusCode.OK)]
    [InlineData("{\"message\":\"Service unavailable\"}", HttpStatusCode.ServiceUnavailable)]
    public async Task RefundAsync_WhenTheStatusAnswerIsNotAStatus_SendsNothing(string body, HttpStatusCode status)
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(body, status);

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).RefundAsync(Refund(100000), CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
        Assert.Single(handler.Requests);
    }
}
