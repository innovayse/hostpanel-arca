using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Application;
using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for <see cref="ArcaStatusMapper"/>: the one place that decides an invoice is paid.</summary>
public class ArcaStatusMapperTests
{
    /// <summary>The order id the tests map.</summary>
    private const string OrderId = "gw-1";

    /// <summary>Builds a successful status.</summary>
    /// <param name="orderStatus">The raw order status.</param>
    /// <param name="amount">The order amount in minor units.</param>
    /// <param name="deposited">The captured amount in minor units.</param>
    /// <param name="currency">The currency as the gateway wrote it.</param>
    /// <returns>The status.</returns>
    private static ArcaOrderStatus Status(int? orderStatus, long? amount = 250000, long? deposited = null, string? currency = "051")
    {
        return new ArcaOrderStatus(0, orderStatus, "ref-1", amount, deposited, null, currency);
    }

    /// <summary>A deposited order is paid, with the captured amount, the currency as a numeric code and the authorization reference.</summary>
    [Fact]
    public void ToGatewayStatus_Deposited_IsPaidWithAmountAndCurrency()
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(2, deposited: 250000), OrderId);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal("ref-1", result.TransactionId);
        Assert.Equal(250000, result.AmountMinor);
        Assert.Equal("051", result.Currency);
        Assert.Equal("orderStatus:2", result.RawStatus);
    }

    /// <summary>The deposited amount wins over the order amount when they differ.</summary>
    [Fact]
    public void ToGatewayStatus_Deposited_ReportsTheCapturedAmountNotTheOrderAmount()
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(2, amount: 250000, deposited: 100000), OrderId);

        Assert.Equal(100000, result.AmountMinor);
    }

    /// <summary>Without a deposited block the order amount stands in, and a currency written as letters is read.</summary>
    [Fact]
    public void ToGatewayStatus_Deposited_FallsBackToTheOrderAmount()
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(2, amount: 90000, currency: "USD"), OrderId);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(90000, result.AmountMinor);
        Assert.Equal("840", result.Currency);
    }

    /// <summary>The order id is the transaction reference when the gateway gives no authorization reference.</summary>
    [Fact]
    public void ToGatewayStatus_Deposited_WithoutAuthReference_UsesTheOrderId()
    {
        var status = Status(2) with { AuthRefNum = null };

        Assert.Equal(OrderId, ArcaStatusMapper.ToGatewayStatus(status, OrderId).TransactionId);
    }

    /// <summary>A deposited order with no amount, or with a currency the plugin does not know, is never paid.</summary>
    /// <param name="amount">The order amount.</param>
    /// <param name="currency">The currency text.</param>
    [Theory]
    [InlineData(null, "051")]
    [InlineData(250000L, null)]
    [InlineData(250000L, "826")]
    public void ToGatewayStatus_DepositedWithoutAmountOrKnownCurrency_IsPending(long? amount, string? currency)
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(2, amount, currency: currency), OrderId);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A reversed, refunded or declined order is a dead session.</summary>
    /// <param name="orderStatus">The order status number.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void ToGatewayStatus_ReversedRefundedOrDeclined_IsDeclined(int orderStatus)
    {
        Assert.Equal(GatewayPaymentState.Declined, ArcaStatusMapper.ToGatewayStatus(Status(orderStatus), OrderId).State);
    }

    /// <summary>A registered, held or 3-D Secure order, a number the plugin does not know and no number at all are pending.</summary>
    /// <param name="orderStatus">The order status number.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(42)]
    [InlineData(null)]
    public void ToGatewayStatus_OtherValues_ArePending(int? orderStatus)
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(orderStatus), OrderId);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
    }

    /// <summary>An unknown order is declined and carries the error code as the raw status.</summary>
    [Fact]
    public void ToUnknownOrderStatus_IsDeclinedWithTheCode()
    {
        var result = ArcaStatusMapper.ToUnknownOrderStatus(new ArcaOrderStatus(9500, null, null, null, null, null, null));

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal("errorCode:9500", result.RawStatus);
    }
}
