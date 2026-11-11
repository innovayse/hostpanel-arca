namespace Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

/// <summary>
/// The gateway <c>errorCode</c> values the plugin interprets. The gateway has more; any other value is a refusal the
/// plugin reports by its number and does not interpret.
/// </summary>
public enum ArcaErrorCode
{
    /// <summary>The request was processed.</summary>
    Success = 0,

    /// <summary>The documented answer for an order id the gateway has no record of.</summary>
    UnregisteredOrderId = 6,

    /// <summary>
    /// The answer some gateways give for an order id they have no record of, as <c>{"message":"...","code":"9500"}</c>
    /// with an HTTP failure status. It means the same as <see cref="UnregisteredOrderId"/>.
    /// </summary>
    WrongOrderId = 9500,
}
