using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

/// <summary>Synthetic gateway answers, shaped like the real ones; no real order id, merchant or payer data is in them.</summary>
internal static class ArcaSamples
{
    /// <summary>The test gateway origin the default settings resolve to.</summary>
    public const string TestGateway = "https://ipaytest.arca.am:8445";

    /// <summary>The gateway order id every sample uses.</summary>
    public const string OrderId = "5d1f0c2e-1111-2222-3333-444455556666";

    /// <summary>The payment page address on the test gateway.</summary>
    public const string FormUrl = TestGateway + "/payment/merchants/pay.html?mdOrder=" + OrderId;

    /// <summary>The answer to an accepted <c>register.do</c>, which carries no error code.</summary>
    public const string Registered = "{\"orderId\":\"" + OrderId + "\",\"formUrl\":\"" + FormUrl + "\"}";

    /// <summary>The answer to an accepted <c>refund.do</c> or <c>reverse.do</c>.</summary>
    public const string Accepted = "{\"errorCode\":\"0\",\"errorMessage\":\"Success\"}";

    /// <summary>The body some gateways answer with, and an HTTP failure status, for an order id they do not know.</summary>
    public const string WrongOrderId = "{\"message\":\"Wrong order id\",\"code\":\"9500\"}";

    /// <summary>Builds an answer to <c>getOrderStatusExtended.do</c> with no error.</summary>
    /// <param name="orderStatus">The order status number.</param>
    /// <param name="amount">The order amount in minor units.</param>
    /// <param name="currency">The currency as the gateway writes it, or <see langword="null"/> to leave it out.</param>
    /// <param name="deposited">The captured amount, or <see langword="null"/> to leave the amount block out.</param>
    /// <param name="refunded">The refunded total, or <see langword="null"/> to leave it out of the amount block.</param>
    /// <returns>The JSON text.</returns>
    public static string Status(int orderStatus, long amount = 250000, string? currency = "051", long? deposited = null, long? refunded = null)
    {
        var members = new List<string>
        {
            "\"errorCode\":\"0\"",
            "\"orderStatus\":" + orderStatus.ToString(CultureInfo.InvariantCulture),
            "\"authRefNum\":\"ref-1\"",
            "\"amount\":" + amount.ToString(CultureInfo.InvariantCulture),
        };

        if (currency is not null)
        {
            members.Add("\"currency\":\"" + currency + "\"");
        }

        var amounts = new List<string>();
        if (deposited is not null)
        {
            amounts.Add("\"depositedAmount\":" + deposited.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (refunded is not null)
        {
            amounts.Add("\"refundedAmount\":" + refunded.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (amounts.Count > 0)
        {
            members.Add("\"paymentAmountInfo\":{" + string.Join(",", amounts) + "}");
        }

        return "{" + string.Join(",", members) + "}";
    }

    /// <summary>Builds a refusal with an error code.</summary>
    /// <param name="errorCode">The error code.</param>
    /// <returns>The JSON text.</returns>
    public static string Error(int errorCode)
    {
        return "{\"errorCode\":\"" + errorCode.ToString(CultureInfo.InvariantCulture) + "\",\"errorMessage\":\"Vendor text that must not leak\"}";
    }
}
