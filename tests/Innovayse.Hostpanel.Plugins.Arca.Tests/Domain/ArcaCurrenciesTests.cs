using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for <see cref="ArcaCurrencies"/>: the numeric codes the host, the gateway and the manifest speak.</summary>
public class ArcaCurrenciesTests
{
    /// <summary>Each offered currency is written as its three digit ISO 4217 code, with the leading zero of the dram.</summary>
    /// <param name="currency">The currency.</param>
    /// <param name="expected">The expected code.</param>
    [Theory]
    [InlineData(ArcaCurrency.Amd, "051")]
    [InlineData(ArcaCurrency.Usd, "840")]
    [InlineData(ArcaCurrency.Eur, "978")]
    [InlineData(ArcaCurrency.Rub, "643")]
    public void ToNumeric_WritesThreeDigits(ArcaCurrency currency, string expected)
    {
        Assert.Equal(expected, ArcaCurrencies.ToNumeric(currency));
    }

    /// <summary>A code written with or without its leading zero, or by letters in any case, names the same currency.</summary>
    /// <param name="text">The text to read.</param>
    /// <param name="expected">The expected currency.</param>
    [Theory]
    [InlineData("051", ArcaCurrency.Amd)]
    [InlineData("51", ArcaCurrency.Amd)]
    [InlineData(" 840 ", ArcaCurrency.Usd)]
    [InlineData("amd", ArcaCurrency.Amd)]
    [InlineData("EUR", ArcaCurrency.Eur)]
    [InlineData("Rub", ArcaCurrency.Rub)]
    public void TryParse_ReadsNumericAndAlphabeticCodes(string text, ArcaCurrency expected)
    {
        Assert.True(ArcaCurrencies.TryParse(text, out var currency));
        Assert.Equal(expected, currency);
    }

    /// <summary>Blank text, a code the plugin does not offer, a negative number and a list of names are all refused.</summary>
    /// <param name="text">The text to read.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("826")]
    [InlineData("GBP")]
    [InlineData("-51")]
    [InlineData("Amd,Usd")]
    public void TryParse_RefusesWhatThePluginDoesNotOffer(string? text)
    {
        Assert.False(ArcaCurrencies.TryParse(text, out _));
    }

    /// <summary>Every offered currency survives a write and a read.</summary>
    [Fact]
    public void ToNumeric_ThenTryParse_RoundTripsEveryCurrency()
    {
        foreach (var currency in Enum.GetValues<ArcaCurrency>())
        {
            Assert.True(ArcaCurrencies.TryParse(ArcaCurrencies.ToNumeric(currency), out var parsed));
            Assert.Equal(currency, parsed);
        }
    }
}
