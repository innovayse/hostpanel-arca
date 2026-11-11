using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for reading a payment status: the gateway is asked, and only its answer decides.</summary>
public class ArcaPaymentGatewayStatusTests
{
    /// <summary>A deposited order is paid, and the question is posted to the status operation with the order id.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenDeposited_IsPaid()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000));

        var status = await TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(250000, status.AmountMinor);
        Assert.Equal("051", status.Currency);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/getOrderStatusExtended.do", request.Uri.AbsoluteUri);
        Assert.Equal(ArcaSamples.OrderId, request.Form["orderId"]);
    }

    /// <summary>An order the payer has not paid yet is pending.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenRegistered_IsPending()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));

        var status = await TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>An order the issuer declined is declined.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenDeclined_IsDeclined()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(6));

        var status = await TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
    }

    /// <summary>The documented unknown-order code is a dead session, not an error.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenTheOrderIsUnregistered_IsDeclined()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(6));

        var status = await TestGateway.Create(handler).GetStatusAsync("nope", CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal("errorCode:6", status.RawStatus);
    }

    /// <summary>An answer with no order status and no error code is not a status, so it throws instead of reading as unpaid.</summary>
    /// <param name="body">The JSON body.</param>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData("{}", HttpStatusCode.OK)]
    [InlineData("{\"errorCode\":\"0\"}", HttpStatusCode.OK)]
    [InlineData("{\"message\":\"Service unavailable\"}", HttpStatusCode.ServiceUnavailable)]
    public async Task GetStatusAsync_WhenTheAnswerHasNoOrderStatus_ThrowsATransportFailure(string body, HttpStatusCode status)
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(body, status);

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
    }

    /// <summary>Any other error code throws, so a reconciler retries instead of reading the refusal as unpaid.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenTheGatewayRefusesTheQuestion_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(5));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Gateway, ex.Kind);
        Assert.Contains("gateway error 5", ex.Message);
        Assert.DoesNotContain("Vendor text", ex.Message);
    }

    /// <summary>Rejected credentials are told apart from a transport failure.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenCredentialsAreRejected_ThrowsUnauthorized()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("{\"message\":\"Unauthorized\"}", HttpStatusCode.Unauthorized);

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Unauthorized, ex.Kind);
    }

    /// <summary>A deposited answer with no currency is never paid.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenDepositedWithoutCurrency_IsPending()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, currency: null));

        var status = await TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }
}
