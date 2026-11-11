using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for <see cref="ArcaLanguages"/>: the page language codes.</summary>
public class ArcaLanguagesTests
{
    /// <summary>Each language is written as the two letter code the gateway takes.</summary>
    /// <param name="language">The language.</param>
    /// <param name="expected">The expected code.</param>
    [Theory]
    [InlineData(ArcaLanguage.Armenian, "hy")]
    [InlineData(ArcaLanguage.Russian, "ru")]
    [InlineData(ArcaLanguage.English, "en")]
    public void ToWire_WritesTheTwoLetterCode(ArcaLanguage language, string expected)
    {
        Assert.Equal(expected, ArcaLanguages.ToWire(language));
    }

    /// <summary>An undefined language is a programming error, not a silent default.</summary>
    [Fact]
    public void ToWire_ThrowsForAnUndefinedLanguage()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArcaLanguages.ToWire((ArcaLanguage)99));
    }

    /// <summary>Codes are read ignoring case and space, and the older Armenian code is accepted.</summary>
    /// <param name="text">The text to read.</param>
    /// <param name="expected">The expected language.</param>
    [Theory]
    [InlineData("hy", ArcaLanguage.Armenian)]
    [InlineData("am", ArcaLanguage.Armenian)]
    [InlineData(" RU ", ArcaLanguage.Russian)]
    [InlineData("En", ArcaLanguage.English)]
    public void TryParse_ReadsOfferedLanguages(string text, ArcaLanguage expected)
    {
        Assert.True(ArcaLanguages.TryParse(text, out var language));
        Assert.Equal(expected, language);
    }

    /// <summary>Blank text and a language the page does not offer are refused.</summary>
    /// <param name="text">The text to read.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("de")]
    public void TryParse_RefusesOtherLanguages(string? text)
    {
        Assert.False(ArcaLanguages.TryParse(text, out _));
    }
}
