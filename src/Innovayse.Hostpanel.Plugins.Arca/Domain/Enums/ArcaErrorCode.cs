namespace Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

/// <summary>
/// The gateway <c>errorCode</c> values the plugin interprets. The gateway has more; any other value is a refusal the
/// plugin reports by its number and does not interpret.
/// </summary>
public enum ArcaErrorCode
{
    /// <summary>The request was processed.</summary>
    Success = 0,

    /// <summary>The documented answer for an order id the gateway has no record of ("unregistered orderId").</summary>
    UnregisteredOrderId = 6,
}
