using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for <see cref="ArcaGatewayUrl"/>: where the merchant password may be posted and where the payer may be sent.</summary>
public class ArcaGatewayUrlTests
{
    /// <summary>An https origin, with or without a port or a trailing slash, is accepted.</summary>
    /// <param name="text">The address.</param>
    [Theory]
    [InlineData("https://gateway.example.am")]
    [InlineData("https://gateway.example.am/")]
    [InlineData("  https://gateway.example.am:8445  ")]
    public void TryParse_AcceptsAnHttpsOrigin(string text)
    {
        Assert.True(ArcaGatewayUrl.TryParse(text, out var origin));
        Assert.NotNull(origin);
    }

    /// <summary>Plain http, credentials, a path, a query, a fragment, an IP literal, localhost, a single label host, a relative address and blank text are refused.</summary>
    /// <param name="text">The address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://gateway.example.am")]
    [InlineData("https://user:pw@gateway.example.am")]
    [InlineData("https://gateway.example.am/payment/rest")]
    [InlineData("https://gateway.example.am/?a=1")]
    [InlineData("https://gateway.example.am/#x")]
    [InlineData("gateway.example.am")]
    [InlineData("https://127.0.0.1")]
    [InlineData("https://10.0.0.5:8443")]
    [InlineData("https://[::1]")]
    [InlineData("https://2130706433")]
    [InlineData("https://localhost")]
    [InlineData("https://app.localhost")]
    [InlineData("https://gateway")]
    [InlineData("https://gateway.example.am.")]
    public void TryParse_RefusesAnythingButAnHttpsOrigin(string? text)
    {
        Assert.False(ArcaGatewayUrl.TryParse(text, out var origin));
        Assert.Null(origin);
    }

    /// <summary>A payment page on the gateway host and port is on the gateway, whatever the case of the host.</summary>
    [Fact]
    public void IsOnGateway_AcceptsTheSameHostAndPort()
    {
        ArcaGatewayUrl.TryParse("https://gateway.example.am:8445", out var gateway);

        Assert.True(ArcaGatewayUrl.IsOnGateway(gateway!, "https://GATEWAY.example.am:8445/pay?id=1"));
    }

    /// <summary>Another host, another port, plain http, credentials, a relative address and nothing are all off the gateway.</summary>
    /// <param name="formUrl">The payment page address.</param>
    [Theory]
    [InlineData("https://evil.example.com:8445/pay")]
    [InlineData("https://gateway.example.am/pay")]
    [InlineData("http://gateway.example.am:8445/pay")]
    [InlineData("https://user@gateway.example.am:8445/pay")]
    [InlineData("/pay")]
    [InlineData(null)]
    public void IsOnGateway_RefusesAnythingElse(string? formUrl)
    {
        ArcaGatewayUrl.TryParse("https://gateway.example.am:8445", out var gateway);

        Assert.False(ArcaGatewayUrl.IsOnGateway(gateway!, formUrl));
    }
}
