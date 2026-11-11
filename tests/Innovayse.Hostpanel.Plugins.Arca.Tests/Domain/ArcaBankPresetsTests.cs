using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for <see cref="ArcaBankPresets"/>: the gateway address of each bank and environment.</summary>
public class ArcaBankPresetsTests
{
    /// <summary>The ArCa preset names a distinct test and live address, and both are valid gateway origins.</summary>
    [Fact]
    public void DefaultBaseUrl_ForArca_NamesAValidOriginPerEnvironment()
    {
        var test = ArcaBankPresets.DefaultBaseUrl(ArcaBank.Arca, ArcaEnvironment.Test);
        var live = ArcaBankPresets.DefaultBaseUrl(ArcaBank.Arca, ArcaEnvironment.Live);

        Assert.NotEqual(test, live);
        Assert.True(ArcaGatewayUrl.TryParse(test, out _));
        Assert.True(ArcaGatewayUrl.TryParse(live, out _));
    }

    /// <summary>A custom address has no preset in either environment.</summary>
    /// <param name="environment">The environment.</param>
    [Theory]
    [InlineData(ArcaEnvironment.Test)]
    [InlineData(ArcaEnvironment.Live)]
    public void DefaultBaseUrl_ForCustom_IsNull(ArcaEnvironment environment)
    {
        Assert.Null(ArcaBankPresets.DefaultBaseUrl(ArcaBank.Custom, environment));
    }

    /// <summary>An undefined bank is a programming error, not a silent null.</summary>
    [Fact]
    public void DefaultBaseUrl_ThrowsForAnUndefinedBank()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArcaBankPresets.DefaultBaseUrl((ArcaBank)99, ArcaEnvironment.Test));
    }

    /// <summary>The origins list holds every preset address and nothing else.</summary>
    [Fact]
    public void Origins_HoldsEveryPresetAddress()
    {
        Assert.Equal(
            new[] { ArcaBankPresets.ArcaTestUrl, ArcaBankPresets.ArcaLiveUrl }.OrderBy(o => o),
            ArcaBankPresets.Origins.OrderBy(o => o));
    }
}
