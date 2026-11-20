using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for the client id derived from the host's client reference.</summary>
public class ArcaClientIdsTests
{
    /// <summary>A plain reference is the id, trimmed.</summary>
    [Fact]
    public void FromClientReference_ReturnsTheTrimmedReference()
    {
        Assert.Equal("client_7-a", ArcaClientIds.FromClientReference(" client_7-a "));
    }

    /// <summary>A blank reference and one with other characters are refused.</summary>
    /// <param name="reference">The refused reference.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("client 7")]
    [InlineData("client/7")]
    public void FromClientReference_WithAnUnusableReference_Throws(string reference)
    {
        Assert.ThrowsAny<ArgumentException>(() => ArcaClientIds.FromClientReference(reference));
    }

    /// <summary>The longest allowed reference passes and one character more is refused.</summary>
    [Fact]
    public void FromClientReference_EnforcesTheLengthLimit()
    {
        Assert.Equal(
            ArcaClientIds.MaxLength, ArcaClientIds.FromClientReference(new string('a', ArcaClientIds.MaxLength)).Length);
        Assert.Throws<ArgumentException>(
            () => ArcaClientIds.FromClientReference(new string('a', ArcaClientIds.MaxLength + 1)));
    }
}
