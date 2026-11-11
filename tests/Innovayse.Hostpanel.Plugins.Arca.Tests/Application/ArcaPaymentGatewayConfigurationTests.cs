using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Arca.Application;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for the settings: which gateway is called, with which currency, and what a bad setting does.</summary>
public class ArcaPaymentGatewayConfigurationTests
{
    /// <summary>Builds an overrides map from pairs, so each test states only the settings it changes.</summary>
    /// <param name="pairs">Setting key and value pairs; a null value removes the setting.</param>
    /// <returns>The map.</returns>
    private static Dictionary<string, string?> Settings(params (string Key, string? Value)[] pairs)
    {
        return pairs.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    /// <summary>Asks the status of the sample order with the given settings and returns the address the request went to.</summary>
    /// <param name="overrides">The settings to change.</param>
    /// <returns>The absolute address of the one request.</returns>
    private static async Task<string> AddressCalledAsync(Dictionary<string, string?> overrides)
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));

        await TestGateway.Create(handler, overrides).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        return Assert.Single(handler.Requests).Uri.AbsoluteUri;
    }

    /// <summary>With no setting but the credentials, the ArCa test gateway is called, so a half-configured plugin moves no real money.</summary>
    [Fact]
    public async Task Defaults_CallTheArcaTestGateway()
    {
        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/getOrderStatusExtended.do", await AddressCalledAsync([]));
    }

    /// <summary>Switching test mode off calls the ArCa live gateway.</summary>
    [Fact]
    public async Task TestModeOff_CallsTheArcaLiveGateway()
    {
        var address = await AddressCalledAsync(Settings(("testMode", "false")));

        Assert.Equal("https://ipay.arca.am/payment/rest/getOrderStatusExtended.do", address);
    }

    /// <summary>A custom bank calls the saved address of the chosen environment, and the bank name is read in any case.</summary>
    [Fact]
    public async Task CustomBank_CallsTheSavedAddressOfTheEnvironment()
    {
        var test = await AddressCalledAsync(Settings(("bank", "Custom"), ("testBaseUrl", "https://test-gateway.example.am")));
        var live = await AddressCalledAsync(Settings(("bank", "custom"), ("testMode", "false"), ("liveBaseUrl", "https://gateway.example.am/")));

        Assert.Equal("https://test-gateway.example.am/payment/rest/getOrderStatusExtended.do", test);
        Assert.Equal("https://gateway.example.am/payment/rest/getOrderStatusExtended.do", live);
    }

    /// <summary>A listed bank uses only its preset: a saved address is ignored, so it can never redirect the credentials.</summary>
    [Fact]
    public async Task ASavedAddress_IsIgnoredForAPreset()
    {
        var address = await AddressCalledAsync(Settings(("testBaseUrl", "https://override.example.am:9443"), ("liveBaseUrl", "https://override.example.am")));

        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/getOrderStatusExtended.do", address);
    }

    /// <summary>A custom bank with no address for the environment is refused before any request.</summary>
    [Fact]
    public async Task CustomBankWithoutAnAddress_Throws()
    {
        var handler = new FakeHttpMessageHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => TestGateway
            .Create(handler, Settings(("bank", "custom")))
            .GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Contains("required", ex.Message);
        Assert.Empty(handler.Requests);
    }

    /// <summary>An address that could carry the password somewhere unsafe is refused, and the message does not repeat it.</summary>
    /// <param name="address">The saved address.</param>
    [Theory]
    [InlineData("http://gateway.example.am")]
    [InlineData("https://user:pw@gateway.example.am")]
    [InlineData("https://gateway.example.am/payment/rest")]
    [InlineData("https://127.0.0.1")]
    [InlineData("https://[::1]")]
    [InlineData("https://localhost")]
    [InlineData("https://gateway")]
    [InlineData("https://app.localhost")]
    public async Task ABadSavedAddress_IsRefusedWithoutEchoingIt(string address)
    {
        var handler = new FakeHttpMessageHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => TestGateway
            .Create(handler, Settings(("bank", "custom"), ("testBaseUrl", address)))
            .GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.DoesNotContain("gateway.example.am", ex.Message);
        Assert.Empty(handler.Requests);
    }

    /// <summary>A missing user name or password is refused before any request.</summary>
    /// <param name="key">The missing setting.</param>
    [Theory]
    [InlineData("username")]
    [InlineData("password")]
    public async Task AMissingCredential_Throws(string key)
    {
        var handler = new FakeHttpMessageHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => TestGateway
            .Create(handler, Settings((key, null)))
            .GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Contains(key, ex.Message);
        Assert.Empty(handler.Requests);
    }

    /// <summary>A switch that is not true or false, and a bank that is not listed, are refused.</summary>
    /// <param name="key">The setting.</param>
    /// <param name="value">The bad value.</param>
    [Theory]
    [InlineData("testMode", "maybe")]
    [InlineData("bank", "nobank")]
    public async Task AMalformedSetting_Throws(string key, string value)
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGateway
            .Create(handler, Settings((key, value)))
            .GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    /// <summary>The currency reads as the dram until another is chosen, and each offered one reads as its numeric code.</summary>
    /// <param name="setting">The saved currency, or null for none.</param>
    /// <param name="expected">The code the host sees.</param>
    [Theory]
    [InlineData(null, "051")]
    [InlineData("840", "840")]
    [InlineData("EUR", "978")]
    [InlineData("643", "643")]
    public void CurrencyCode_ReadsTheSetting(string? setting, string expected)
    {
        var gateway = TestGateway.Create(new FakeHttpMessageHandler(), Settings(("currency", setting)));

        Assert.Equal(expected, gateway.CurrencyCode);
    }

    /// <summary>A currency the plugin does not offer reads as a code that matches no invoice, so the method is not offered.</summary>
    [Fact]
    public void CurrencyCode_ForAnUnsupportedCurrency_MatchesNoInvoice()
    {
        var gateway = TestGateway.Create(new FakeHttpMessageHandler(), Settings(("currency", "826")));

        Assert.Equal("000", gateway.CurrencyCode);
        Assert.False(((IPaymentPlugin)gateway).AcceptsCurrency("826"));
        Assert.False(((IPaymentPlugin)gateway).AcceptsCurrency("051"));
    }

    /// <summary>An unsupported currency refuses to register an order.</summary>
    [Fact]
    public async Task CreatePaymentAsync_WithAnUnsupportedCurrency_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        var gateway = TestGateway.Create(handler, Settings(("currency", "826")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.CreatePaymentAsync(
            new PaymentInstruction("INV1-1755850000", 1000, "https://portal.example.com/result", null, null),
            CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    /// <summary>The plugin id is the middle segment of every setting key and equals the manifest id.</summary>
    [Fact]
    public void PluginId_IsArca()
    {
        Assert.Equal("arca", ArcaPaymentGateway.PluginId);
    }

    /// <summary>A refusal is logged by its code only: neither the password, the user name nor the gateway text reaches the log.</summary>
    [Fact]
    public async Task ARefusal_LogsNoCredentialAndNoGatewayText()
    {
        var logger = new RecordingLogger<ArcaPaymentGateway>();
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(5));

        await Assert.ThrowsAnyAsync<Exception>(() => TestGateway
            .Create(handler, logger: logger)
            .GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.NotEmpty(logger.Messages);
        foreach (var message in logger.Messages)
        {
            Assert.DoesNotContain(TestGateway.Password, message);
            Assert.DoesNotContain("Vendor text", message);
        }
    }
}
