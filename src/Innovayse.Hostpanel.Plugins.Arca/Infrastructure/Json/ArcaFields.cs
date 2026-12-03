namespace Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Json;

/// <summary>The names of the form fields the gateway takes and the JSON members it answers with.</summary>
internal static class ArcaFields
{
    /// <summary>Request: the merchant API user name.</summary>
    public const string UserName = "userName";

    /// <summary>Request: the merchant API password.</summary>
    public const string Password = "password";

    /// <summary>Request: the merchant order number.</summary>
    public const string OrderNumber = "orderNumber";

    /// <summary>Request and answer: the gateway's order id.</summary>
    public const string OrderId = "orderId";

    /// <summary>Request and answer: the amount in minor units.</summary>
    public const string Amount = "amount";

    /// <summary>Request and answer: the ISO 4217 currency.</summary>
    public const string Currency = "currency";

    /// <summary>Request: the address the payer returns to.</summary>
    public const string ReturnUrl = "returnUrl";

    /// <summary>Request: the order description.</summary>
    public const string Description = "description";

    /// <summary>Request: the payment page language.</summary>
    public const string Language = "language";

    /// <summary>Answer: the error code of a processed request.</summary>
    public const string ErrorCode = "errorCode";

    /// <summary>Answer: the payment page address.</summary>
    public const string FormUrl = "formUrl";

    /// <summary>Answer: the order status.</summary>
    public const string OrderStatus = "orderStatus";

    /// <summary>Answer: the action code of the last payment attempt, the reason a payment was declined.</summary>
    public const string ActionCode = "actionCode";

    /// <summary>Answer: the authorization reference.</summary>
    public const string AuthRefNum = "authRefNum";

    /// <summary>Answer: the block holding the captured and refunded amounts.</summary>
    public const string PaymentAmountInfo = "paymentAmountInfo";

    /// <summary>Answer, inside the amount block: the captured amount.</summary>
    public const string DepositedAmount = "depositedAmount";

    /// <summary>Answer, inside the amount block: the total refunded.</summary>
    public const string RefundedAmount = "refundedAmount";

    /// <summary>Request: the merchant's id for the client a saved card belongs to.</summary>
    public const string ClientId = "clientId";

    /// <summary>Request and answer: the gateway's id of a saved card.</summary>
    public const string BindingId = "bindingId";

    /// <summary>Request of <c>paymentOrderBinding.do</c>: the gateway's order id, which that operation calls <c>mdOrder</c>.</summary>
    public const string MdOrder = "mdOrder";

    /// <summary>Answer of <c>getBindings.do</c>: the list of saved cards.</summary>
    public const string Bindings = "bindings";

    /// <summary>Answer, in the list of saved cards and in the card block of an order: the masked card number.</summary>
    public const string MaskedPan = "maskedPan";

    /// <summary>Answer of <c>getBindings.do</c>: the expiry of a saved card.</summary>
    public const string ExpiryDate = "expiryDate";

    /// <summary>Answer of <c>paymentOrderBinding.do</c>: the address of a 3-D Secure step, when the gateway asks for one.</summary>
    public const string AcsUrl = "acsUrl";

    /// <summary>Answer of <c>getOrderStatusExtended.do</c>: the block naming the saved card the payment created or used.</summary>
    public const string BindingInfo = "bindingInfo";

    /// <summary>Answer of <c>getOrderStatusExtended.do</c>: the block describing the card of the payment.</summary>
    public const string CardAuthInfo = "cardAuthInfo";

    /// <summary>Answer, inside the card block: the card expiry.</summary>
    public const string Expiration = "expiration";
}
