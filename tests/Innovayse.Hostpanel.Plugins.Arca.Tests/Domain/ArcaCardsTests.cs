using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for reading a saved card the gateway reports into the values of a stored method.</summary>
public class ArcaCardsTests
{
    /// <summary>The last four digits of a masked number are kept; anything else is no label.</summary>
    /// <param name="maskedPan">The number as the gateway wrote it.</param>
    /// <param name="expected">The expected last four digits, or null.</param>
    [Theory]
    [InlineData("411111**1111", "1111")]
    [InlineData("4111111111119876", "9876")]
    [InlineData("12", null)]
    [InlineData("4111********ABCD", null)]
    [InlineData(null, null)]
    public void Last4_ReadsTheTrailingDigits(string? maskedPan, string? expected)
    {
        Assert.Equal(expected, ArcaCards.Last4(maskedPan));
    }

    /// <summary>An expiry written as year then month is read.</summary>
    [Fact]
    public void Expiry_ReadsYearThenMonth()
    {
        Assert.Equal((12, 2030), ArcaCards.Expiry("203012"));
    }

    /// <summary>An expiry that is missing, not digits, the wrong length or an impossible month is reported as none.</summary>
    /// <param name="expiry">The expiry as the gateway wrote it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1230")]
    [InlineData("2030-12")]
    [InlineData("203013")]
    [InlineData("203000")]
    public void Expiry_WhenNotUnderstood_IsNone(string? expiry)
    {
        Assert.Equal((0, 0), ArcaCards.Expiry(expiry));
    }

    /// <summary>A binding becomes a stored method referenced by its binding id.</summary>
    [Fact]
    public void ToSavedMethod_ReferencesTheBindingId()
    {
        var method = ArcaCards.ToSavedMethod("bind-1", "411111**1111", "203012", true);

        Assert.Equal("bind-1", method.MethodRef);
        Assert.Equal("1111", method.Last4);
        Assert.Equal(12, method.ExpiryMonth);
        Assert.Equal(2030, method.ExpiryYear);
        Assert.True(method.IsDefault);
        Assert.Null(method.Brand);
    }
}
