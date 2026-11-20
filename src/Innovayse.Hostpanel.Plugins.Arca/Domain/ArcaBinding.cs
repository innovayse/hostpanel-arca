namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>One card binding the gateway keeps for a client (<c>getBindings.do</c>).</summary>
/// <param name="BindingId">The gateway's id of the binding, which is also the stored method reference.</param>
/// <param name="MaskedPan">The masked card number as the gateway writes it, or <see langword="null"/>.</param>
/// <param name="ExpiryDate">The card expiry as the gateway writes it (see <see cref="ArcaCards"/>), or <see langword="null"/>.</param>
internal sealed record ArcaBinding(string BindingId, string? MaskedPan, string? ExpiryDate);
