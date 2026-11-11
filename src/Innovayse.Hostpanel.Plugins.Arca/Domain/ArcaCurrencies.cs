using System.Globalization;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>
/// The mapping between <see cref="ArcaCurrency"/> and the ISO 4217 numeric text the host, the gateway and the manifest
/// speak. The gateway may also answer with the alphabetic code, so reading accepts both.
/// </summary>
internal static class ArcaCurrencies
{
    /// <summary>The currency used when the administrator has not chosen one: Armenian dram.</summary>
    public const ArcaCurrency Default = ArcaCurrency.Amd;

    /// <summary>The numeric code reported while the configured currency is not one the plugin offers; it matches no invoice.</summary>
    public const string UnknownNumeric = "000";

    /// <summary>Writes a currency as its three digit numeric code.</summary>
    /// <param name="currency">The currency.</param>
    /// <returns>The code with leading zeros, for example <c>051</c>.</returns>
    public static string ToNumeric(ArcaCurrency currency)
    {
        return ((int)currency).ToString("000", CultureInfo.InvariantCulture);
    }

    /// <summary>Reads a currency written as a numeric code, with or without leading zeros, or as an alphabetic code.</summary>
    /// <param name="text">A code such as <c>051</c>, <c>51</c> or <c>amd</c>.</param>
    /// <param name="currency">The currency when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the text names a currency the plugin offers.</returns>
    public static bool TryParse(string? text, out ArcaCurrency currency)
    {
        currency = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim();
        if (int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            if (!Enum.IsDefined(typeof(ArcaCurrency), number))
            {
                return false;
            }

            currency = (ArcaCurrency)number;
            return true;
        }

        // Matched by name one value at a time: Enum.TryParse would also accept a comma separated list.
        foreach (var candidate in Enum.GetValues<ArcaCurrency>())
        {
            if (string.Equals(candidate.ToString(), trimmed, StringComparison.OrdinalIgnoreCase))
            {
                currency = candidate;
                return true;
            }
        }

        return false;
    }
}
