using System.Globalization;
using Hostpanel.Sdk.Plugins.StoredCredentials;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>Turns the card details the gateway reports into the display values of a <see cref="SavedMethod"/>.</summary>
/// <remarks>
/// The gateway writes a masked number such as <c>411111**1111</c> and an expiry as <c>YYYYMM</c>. The number is read for
/// its last four digits and an expiry of six digits as year then month; anything else is reported as no label or no
/// expiry rather than guessed. See the assumptions in the README.
/// </remarks>
internal static class ArcaCards
{
    /// <summary>The number of trailing digits shown for a card.</summary>
    private const int LastDigits = 4;

    /// <summary>The length of an expiry written as <c>YYYYMM</c>.</summary>
    private const int ExpiryLength = 6;

    /// <summary>The length of the year part of an expiry.</summary>
    private const int YearLength = 4;

    /// <summary>Reads the last four digits of a masked card number.</summary>
    /// <param name="maskedPan">The masked number as the gateway wrote it, or <see langword="null"/>.</param>
    /// <returns>The last four digits, or <see langword="null"/> when the number does not end in four digits.</returns>
    public static string? Last4(string? maskedPan)
    {
        if (maskedPan is null || maskedPan.Length < LastDigits)
        {
            return null;
        }

        var tail = maskedPan[^LastDigits..];
        return tail.All(char.IsAsciiDigit) ? tail : null;
    }

    /// <summary>Reads the expiry month and year.</summary>
    /// <param name="expiry">The expiry as the gateway wrote it, or <see langword="null"/>.</param>
    /// <returns>The month (1 to 12) and the four digit year, or zeros when the expiry is missing or not understood.</returns>
    public static (int Month, int Year) Expiry(string? expiry)
    {
        if (expiry is null || expiry.Length != ExpiryLength || !expiry.All(char.IsAsciiDigit))
        {
            return (0, 0);
        }

        var year = int.Parse(expiry[..YearLength], CultureInfo.InvariantCulture);
        var month = int.Parse(expiry[YearLength..], CultureInfo.InvariantCulture);
        return month is >= 1 and <= 12 ? (month, year) : (0, 0);
    }

    /// <summary>Builds the stored method a binding stands for.</summary>
    /// <param name="bindingId">The gateway's id of the binding, used as the method reference.</param>
    /// <param name="maskedPan">The masked card number, or <see langword="null"/>.</param>
    /// <param name="expiry">The card expiry, or <see langword="null"/>.</param>
    /// <param name="isDefault">Whether the method is the client's default.</param>
    /// <returns>The method.</returns>
    public static SavedMethod ToSavedMethod(string bindingId, string? maskedPan, string? expiry, bool isDefault)
    {
        var (month, year) = Expiry(expiry);
        return new SavedMethod(bindingId, null, Last4(maskedPan), month, year, isDefault);
    }
}
