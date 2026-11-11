using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>
/// The gateway addresses of every bank that has a preset. An address is the origin only, scheme and host and an
/// optional port; the API client adds the REST path. A bank is added here and in <see cref="ArcaBank"/>, and only once
/// both of its addresses are confirmed, because the merchant password is posted to whatever address the preset names.
/// </summary>
internal static class ArcaBankPresets
{
    /// <summary>The ArCa processing center's test gateway.</summary>
    public const string ArcaTestUrl = "https://ipaytest.arca.am:8445";

    /// <summary>The ArCa processing center's live gateway.</summary>
    public const string ArcaLiveUrl = "https://ipay.arca.am";

    /// <summary>Gets every preset address of every bank and environment, which the manifest lists as the origins the plugin talks to.</summary>
    public static IReadOnlyList<string> Origins { get; } = Enum.GetValues<ArcaBank>()
        .SelectMany(bank => Enum.GetValues<ArcaEnvironment>().Select(environment => DefaultBaseUrl(bank, environment)))
        .OfType<string>()
        .ToList();

    /// <summary>Gets the address a bank's preset names for an environment.</summary>
    /// <param name="bank">The bank.</param>
    /// <param name="environment">The environment.</param>
    /// <returns>The gateway origin, or <see langword="null"/> for <see cref="ArcaBank.Custom"/>, which has no preset.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The bank or the environment is not a defined value.</exception>
    public static string? DefaultBaseUrl(ArcaBank bank, ArcaEnvironment environment)
    {
        return (bank, environment) switch
        {
            (ArcaBank.Arca, ArcaEnvironment.Test) => ArcaTestUrl,
            (ArcaBank.Arca, ArcaEnvironment.Live) => ArcaLiveUrl,
            (ArcaBank.Custom, ArcaEnvironment.Test or ArcaEnvironment.Live) => null,
            _ => throw new ArgumentOutOfRangeException(nameof(bank), bank, "The bank and environment pair is not defined."),
        };
    }
}
