using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>Maps the host's ISO 639-1 language to the <c>language</c> value of the gateway's payment page.</summary>
internal static class ArcaLanguages
{
    /// <summary>The page language used when neither the payer's language nor the setting names an offered one: Armenian.</summary>
    public const ArcaLanguage Default = ArcaLanguage.Armenian;

    /// <summary>The wire value of <see cref="ArcaLanguage.Armenian"/>.</summary>
    private const string ArmenianCode = "hy";

    /// <summary>The older Armenian code some callers still send; read as <see cref="ArcaLanguage.Armenian"/>.</summary>
    private const string ArmenianLegacyCode = "am";

    /// <summary>The wire value of <see cref="ArcaLanguage.Russian"/>.</summary>
    private const string RussianCode = "ru";

    /// <summary>The wire value of <see cref="ArcaLanguage.English"/>.</summary>
    private const string EnglishCode = "en";

    /// <summary>Writes a language as the value the gateway takes.</summary>
    /// <param name="language">The language.</param>
    /// <returns>The two letter code.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The language is not a defined value.</exception>
    public static string ToWire(ArcaLanguage language)
    {
        return language switch
        {
            ArcaLanguage.Armenian => ArmenianCode,
            ArcaLanguage.Russian => RussianCode,
            ArcaLanguage.English => EnglishCode,
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "The language is not defined."),
        };
    }

    /// <summary>Reads a language code.</summary>
    /// <param name="text">The host's ISO 639-1 code, or the saved setting; case and surrounding space are ignored.</param>
    /// <param name="language">The language when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the text names a language the page offers.</returns>
    public static bool TryParse(string? text, out ArcaLanguage language)
    {
        language = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        switch (text.Trim().ToLowerInvariant())
        {
            case ArmenianCode:
            case ArmenianLegacyCode:
                language = ArcaLanguage.Armenian;
                return true;
            case RussianCode:
                language = ArcaLanguage.Russian;
                return true;
            case EnglishCode:
                language = ArcaLanguage.English;
                return true;
            default:
                return false;
        }
    }
}
