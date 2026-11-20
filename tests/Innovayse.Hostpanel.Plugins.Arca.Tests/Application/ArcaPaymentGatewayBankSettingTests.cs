using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for reading the bank setting: only a bank's own name selects it.</summary>
public class ArcaPaymentGatewayBankSettingTests
{
    /// <summary>The bank is matched by name whatever the case, and an unset bank is the ArCa processing center.</summary>
    /// <param name="setting">The saved bank, or null for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("arca")]
    [InlineData(" ARCA ")]
    public async Task Bank_WhenNamed_UsesTheArcaTestGateway(string? setting)
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(0));

        await TestGateway.Create(handler, new Dictionary<string, string?> { ["bank"] = setting })
            .GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.StartsWith(ArcaSamples.TestGateway, Assert.Single(handler.Requests).Uri.AbsoluteUri, StringComparison.Ordinal);
    }

    /// <summary>A number or a list of names is not a bank, although the enum parser would accept both.</summary>
    /// <param name="setting">The refused value.</param>
    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("99")]
    [InlineData("arca,custom")]
    public async Task Bank_WhenNotAName_IsRefusedBeforeTheGatewayIsCalled(string setting)
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => TestGateway.Create(handler, new Dictionary<string, string?> { ["bank"] = setting })
                .GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None));

        Assert.Empty(handler.Requests);
    }
}
