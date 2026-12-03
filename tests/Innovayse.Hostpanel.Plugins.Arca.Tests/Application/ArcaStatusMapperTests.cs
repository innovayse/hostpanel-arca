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

    /// <summary>A deposited order with no deposited amount, or a deposited amount of zero, is pending even when the order amount is known.</summary>
    /// <param name="deposited">The captured amount, or null for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    public void ToGatewayStatus_DepositedWithoutACapturedAmount_IsPending(long? deposited)
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(2, amount: 250000, deposited: deposited), OrderId);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A currency written as letters is read as its numeric code.</summary>
    [Fact]
    public void ToGatewayStatus_Deposited_ReadsAnAlphabeticCurrency()
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(2, deposited: 90000, currency: "USD"), OrderId);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal("840", result.Currency);
    }

    /// <summary>The order id is the transaction reference when the gateway gives no authorization reference.</summary>
    [Fact]
    public void ToGatewayStatus_Deposited_WithoutAuthReference_UsesTheOrderId()
    {
        var status = Status(2, deposited: 250000) with { AuthRefNum = null };

        Assert.Equal(OrderId, ArcaStatusMapper.ToGatewayStatus(status, OrderId).TransactionId);
    }

    /// <summary>A deposited order with no currency, or one the plugin does not know, is never paid.</summary>
    /// <param name="currency">The currency text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("826")]
    public void ToGatewayStatus_DepositedWithoutAKnownCurrency_IsPending(string? currency)
    {
        var result = ArcaStatusMapper.ToGatewayStatus(Status(2, deposited: 250000, currency: currency), OrderId);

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
        var result = ArcaStatusMapper.ToUnknownOrderStatus(new ArcaOrderStatus(6, null, null, null, null, null, null));

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Equal("errorCode:6", result.RawStatus);
    }

    /// <summary>A declined order carries the reason its action code gives; a reversed order carries none.</summary>
    [Fact]
    public void ToGatewayStatus_DeclinedWithActionCode_CarriesTheFailureReason()
    {
        var declined = new ArcaOrderStatus(0, 6, null, 250000, null, null, "051", ActionCode: 116);
        var reversed = new ArcaOrderStatus(0, 3, null, 250000, null, null, "051", ActionCode: 116);

        Assert.Equal(PaymentFailureReason.InsufficientFunds, ArcaStatusMapper.ToGatewayStatus(declined, OrderId).FailureReason);
        Assert.Null(ArcaStatusMapper.ToGatewayStatus(reversed, OrderId).FailureReason);
    }
}
