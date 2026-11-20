namespace Innovayse.Hostpanel.Plugins.Arca.Infrastructure;

/// <summary>The REST path and the operation names of an ArCa gateway.</summary>
internal static class ArcaEndpoints
{
    /// <summary>The path below the gateway origin that holds every operation, without slashes at either end.</summary>
    public const string BasePath = "payment/rest";

    /// <summary>Registers a one-stage order.</summary>
    public const string Register = "register.do";

    /// <summary>Reads the extended status of an order.</summary>
    public const string GetOrderStatusExtended = "getOrderStatusExtended.do";

    /// <summary>Refunds a deposited order.</summary>
    public const string Refund = "refund.do";

    /// <summary>Reverses an order that is not settled.</summary>
    public const string Reverse = "reverse.do";

    /// <summary>Lists the cards a client has saved.</summary>
    public const string GetBindings = "getBindings.do";

    /// <summary>Removes a saved card.</summary>
    public const string UnbindCard = "unBindCard.do";

    /// <summary>Pays a registered order with a saved card.</summary>
    public const string PaymentOrderBinding = "paymentOrderBinding.do";
}
