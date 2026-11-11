namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>An order the gateway registered.</summary>
/// <param name="OrderId">The gateway's order id; every later status, refund and reverse call is keyed by it.</param>
/// <param name="FormUrl">The address of the hosted payment page the payer is redirected to.</param>
internal sealed record ArcaRegisteredOrder(string OrderId, string FormUrl);
