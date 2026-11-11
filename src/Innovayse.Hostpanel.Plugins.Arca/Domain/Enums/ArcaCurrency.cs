namespace Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

/// <summary>
/// The currencies the plugin offers. Each value is the currency's ISO 4217 numeric code, so the enum value is also the
/// code the host, the gateway and <c>plugin.json</c> speak. Every one has an ISO minor unit of two decimals, so the
/// amount in minor units the host sends is already the amount the gateway expects and nothing is converted.
/// </summary>
public enum ArcaCurrency
{
    /// <summary>Armenian dram, code 051.</summary>
    Amd = 51,

    /// <summary>Russian ruble, code 643.</summary>
    Rub = 643,

    /// <summary>US dollar, code 840.</summary>
    Usd = 840,

    /// <summary>Euro, code 978.</summary>
    Eur = 978,
}
