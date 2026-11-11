namespace Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

/// <summary>
/// The <c>orderStatus</c> values of <c>getOrderStatusExtended.do</c> that the plugin knows. Only <see cref="Deposited"/>
/// is paid; see <c>ArcaStatusMapper</c> for how each value maps to the host's payment state.
/// </summary>
public enum ArcaOrderStatusCode
{
    /// <summary>The order is registered and not paid yet.</summary>
    Registered = 0,

    /// <summary>The amount is held on the card but not captured.</summary>
    PreAuthorized = 1,

    /// <summary>The amount is captured: the payment is complete.</summary>
    Deposited = 2,

    /// <summary>The hold was cancelled before capture.</summary>
    AuthorizationReversed = 3,

    /// <summary>A completed payment was refunded.</summary>
    Refunded = 4,

    /// <summary>The payer's 3-D Secure authentication is in progress.</summary>
    AcsAuthenticationInitiated = 5,

    /// <summary>The issuer declined the authorization.</summary>
    AuthorizationDeclined = 6,
}
