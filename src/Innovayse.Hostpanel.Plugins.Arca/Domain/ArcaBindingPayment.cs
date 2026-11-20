using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>What <c>paymentOrderBinding.do</c> answered when a registered order was paid with a stored card.</summary>
/// <param name="ErrorCode">The gateway's error code; <see cref="ArcaErrorCode.Success"/> when the answer carried none.</param>
/// <param name="RequiresAuthentication">
/// Whether the gateway answered with a 3-D Secure step (<c>acsUrl</c>), which needs the payer and cannot finish
/// unattended.
/// </param>
internal sealed record ArcaBindingPayment(int ErrorCode, bool RequiresAuthentication)
{
    /// <summary>Gets a value indicating whether the gateway accepted the payment without asking for the payer.</summary>
    public bool IsAccepted => ErrorCode == (int)ArcaErrorCode.Success && !RequiresAuthentication;

    /// <summary>
    /// Gets a value indicating whether the gateway took the payment up to a 3-D Secure step, which the payer finishes on
    /// the order's payment page.
    /// </summary>
    public bool NeedsPayer => ErrorCode == (int)ArcaErrorCode.Success && RequiresAuthentication;
}
