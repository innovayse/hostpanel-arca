using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>
/// What <c>getOrderStatusExtended.do</c> answered for one order. A refusal by the gateway is data here, not an
/// exception, so the caller decides what each error code means for the operation it is doing.
/// </summary>
/// <param name="ErrorCode">The gateway's error code; <see cref="ArcaErrorCode.Success"/> when the answer carried none.</param>
/// <param name="OrderStatus">The raw <c>orderStatus</c>, or <see langword="null"/> when the answer carried none.</param>
/// <param name="AuthRefNum">The authorization reference of the payment, or <see langword="null"/> when there is none.</param>
/// <param name="AmountMinor">The order amount in minor units, or <see langword="null"/> when the answer carried none.</param>
/// <param name="DepositedMinor">The amount captured in minor units, or <see langword="null"/> when the answer carried none.</param>
/// <param name="RefundedMinor">The total refunded so far in minor units, or <see langword="null"/> when the answer carried none.</param>
/// <param name="Currency">The currency as the gateway wrote it, or <see langword="null"/> when the answer carried none.</param>
/// <param name="BindingId">The gateway's id of the binding the payment created or used (<c>bindingInfo.bindingId</c>), or <see langword="null"/> when there is none.</param>
/// <param name="MaskedPan">The masked card number of the payment (<c>cardAuthInfo.maskedPan</c>), or <see langword="null"/>.</param>
/// <param name="Expiration">The card expiry of the payment (<c>cardAuthInfo.expiration</c>), or <see langword="null"/>.</param>
/// <param name="ActionCode">The issuer or processing action code of the last payment attempt (<c>actionCode</c>), or <see langword="null"/> when the answer carried none.</param>
internal sealed record ArcaOrderStatus(
    int ErrorCode,
    int? OrderStatus,
    string? AuthRefNum,
    long? AmountMinor,
    long? DepositedMinor,
    long? RefundedMinor,
    string? Currency,
    string? BindingId = null,
    string? MaskedPan = null,
    string? Expiration = null,
    int? ActionCode = null)
{
    /// <summary>Gets a value indicating whether the gateway processed the request.</summary>
    public bool IsSuccess => ErrorCode == (int)ArcaErrorCode.Success;

    /// <summary>Gets a value indicating whether the gateway has no record of the order id.</summary>
    public bool IsUnknownOrder => ErrorCode == (int)ArcaErrorCode.UnregisteredOrderId;

    /// <summary>Gets the order status as a known value, or <see langword="null"/> when there is none or the value is not one the plugin knows.</summary>
    public ArcaOrderStatusCode? Code =>
        OrderStatus is { } value && Enum.IsDefined(typeof(ArcaOrderStatusCode), value) ? (ArcaOrderStatusCode)value : null;
}
