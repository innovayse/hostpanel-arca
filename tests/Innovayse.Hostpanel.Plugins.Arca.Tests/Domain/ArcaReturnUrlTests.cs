using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for <see cref="ArcaReturnUrl"/>: the addresses the gateway may send a payer back to.</summary>
public class ArcaReturnUrlTests
{
    /// <summary>An absolute https address with a query is allowed.</summary>
    [Fact]
    public void IsAllowed_AcceptsAnAbsoluteHttpsAddress()
    {
        Assert.True(ArcaReturnUrl.IsAllowed("https://portal.example.com/payment/result?invoice=42"));
    }

    /// <summary>Plain http, credentials, a relative address and nothing are refused.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("http://portal.example.com/result")]
    [InlineData("https://user:pw@portal.example.com/result")]
    [InlineData("/payment/result")]
    [InlineData("")]
    [InlineData(null)]
    public void IsAllowed_RefusesAnythingElse(string? url)
    {
        Assert.False(ArcaReturnUrl.IsAllowed(url));
    }
}
