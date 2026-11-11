namespace Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

/// <summary>
/// The gateway a merchant account belongs to, chosen in the <c>bank</c> setting by its lower case name. A preset carries
/// the gateway's test and live addresses; <see cref="Custom"/> carries none, so the administrator supplies them.
/// Adding a bank is one value here and one pair of addresses in <c>ArcaBankPresets</c>.
/// </summary>
public enum ArcaBank
{
    /// <summary>The ArCa processing center's own payment gateway.</summary>
    Arca = 1,

    /// <summary>A gateway of the ArCa protocol at an address the administrator enters, for a bank that has no preset.</summary>
    Custom = 2,
}
