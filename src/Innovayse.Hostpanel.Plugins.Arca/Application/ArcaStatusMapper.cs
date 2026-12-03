using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Application;

/// <summary>
/// Turns what the gateway said about an order into the host's payment state. This is the one place that decides an
/// invoice is paid, and only a deposited order that reports a captured amount and its currency is.
/// </summary>
internal static class ArcaStatusMapper
{
    /// <summary>The prefix of the raw status reported for an <c>orderStatus</c> the gateway returned.</summary>
    private const string RawOrderStatusPrefix = "orderStatus:";

    /// <summary>The prefix of the raw status reported for an <c>errorCode</c> the gateway returned.</summary>
    private const string RawErrorCodePrefix = "errorCode:";

    /// <summary>The raw status text when the answer carried no <c>orderStatus</c>.</summary>
    private const string NoOrderStatus = "none";

    /// <summary>Maps a status the gateway answered without an error.</summary>
    /// <param name="status">The status; its error code is success.</param>
    /// <param name="gatewayOrderId">The gateway's order id, the transaction reference when the gateway gives no better one.</param>
    /// <returns>
    /// Paid for a deposited order with a captured amount and a known currency. Declined for a reversed, refunded or declined
    /// order, which the host reads as a dead session; a declined one also carries the reason the action code gives. Pending for everything else, including a value the plugin does
    /// not know, so an unclear answer never releases goods.
    /// </returns>
    public static GatewayPaymentStatus ToGatewayStatus(ArcaOrderStatus status, string gatewayOrderId)
    {
        var raw = RawOrderStatusPrefix + (status.OrderStatus?.ToString(CultureInfo.InvariantCulture) ?? NoOrderStatus);
        switch (status.Code)
        {
            case ArcaOrderStatusCode.Deposited:
                return Deposited(status, gatewayOrderId, raw);
            case ArcaOrderStatusCode.AuthorizationDeclined:
                // Only a declined payment has a reason; a reversed or refunded order was not refused by anyone.
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw)
                {
                    FailureReason = ArcaDeclineReasons.FromActionCode(status.ActionCode),
                };
            case ArcaOrderStatusCode.AuthorizationReversed:
            case ArcaOrderStatusCode.Refunded:
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw);
            default:
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }
    }

    /// <summary>Maps the answer for an order the gateway has no record of: the session is dead.</summary>
    /// <param name="status">The status whose error code says the order is unknown.</param>
    /// <returns>A declined state carrying the error code as the raw status.</returns>
    public static GatewayPaymentStatus ToUnknownOrderStatus(ArcaOrderStatus status)
    {
        return new GatewayPaymentStatus(
            GatewayPaymentState.Declined,
            null,
            RawErrorCodePrefix + status.ErrorCode.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Maps a deposited order.</summary>
    /// <param name="status">The deposited status.</param>
    /// <param name="gatewayOrderId">The gateway's order id.</param>
    /// <param name="raw">The raw status text.</param>
    /// <returns>
    /// Paid with the captured amount and currency, or pending when the answer lacks the captured amount or the currency.
    /// A card the gateway saved for the payer is reported as the saved method of the payment.
    /// </returns>
    private static GatewayPaymentStatus Deposited(ArcaOrderStatus status, string gatewayOrderId, string raw)
    {
        // Paid needs the amount the gateway says it captured. The order amount is deliberately not a fallback: it is what
        // was asked for, not what was taken, and reporting it would let a paid status with no captured amount pass the
        // host check against the invoice.
        if (status.DepositedMinor is not > 0 || !ArcaCurrencies.TryParse(status.Currency, out var currency))
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        return new GatewayPaymentStatus(
            GatewayPaymentState.Paid,
            status.AuthRefNum ?? gatewayOrderId,
            raw,
            status.DepositedMinor,
            ArcaCurrencies.ToNumeric(currency),
            status.BindingId is null ? null : ArcaCards.ToSavedMethod(status.BindingId, status.MaskedPan, status.Expiration, false));
    }
}
