using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>What the plugin asks the gateway to register as an order.</summary>
/// <param name="OrderNumber">The merchant order number the host chose, unique per attempt.</param>
/// <param name="AmountMinor">The amount in minor units of <paramref name="Currency"/>, which is also how the gateway takes it.</param>
/// <param name="Currency">The currency to charge in.</param>
/// <param name="ReturnUrl">The absolute https address the gateway sends the payer back to.</param>
/// <param name="Description">The free-form order description, or <see langword="null"/>; the client cleans it to the gateway's rules.</param>
/// <param name="Language">The language of the payment page.</param>
/// <param name="ClientId">The <c>clientId</c> to file the payer's card under so the gateway keeps it as a binding; null for a payment that does not save the card.</param>
internal sealed record ArcaOrderRegistration(
    string OrderNumber,
    long AmountMinor,
    ArcaCurrency Currency,
    string ReturnUrl,
    string? Description,
    ArcaLanguage Language,
    string? ClientId = null);
