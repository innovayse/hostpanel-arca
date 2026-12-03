using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for <see cref="ArcaDeclineReasons"/>: the gateway's action code becomes the host's neutral reason.</summary>
public class ArcaDeclineReasonsTests
{
    /// <summary>Each listed action code maps to its reason.</summary>
    /// <param name="code">The action code.</param>
    /// <param name="expected">The expected reason.</param>
    [Theory]
    [InlineData(116, PaymentFailureReason.InsufficientFunds)]
    [InlineData(20, PaymentFailureReason.InsufficientFunds)]
    [InlineData(101, PaymentFailureReason.ExpiredPaymentMethod)]
    [InlineData(111, PaymentFailureReason.InvalidPaymentDetails)]
    [InlineData(-2006, PaymentFailureReason.AuthenticationFailed)]
    [InlineData(151, PaymentFailureReason.FraudSuspected)]
    [InlineData(121, PaymentFailureReason.LimitExceeded)]
    [InlineData(2003, PaymentFailureReason.PaymentMethodNotSupported)]
    [InlineData(2030, PaymentFailureReason.PaymentMethodBlocked)]
    [InlineData(998, PaymentFailureReason.ProcessingError)]
    public void FromActionCode_KnownCode_MapsToItsReason(int code, PaymentFailureReason expected)
    {
        Assert.Equal(expected, ArcaDeclineReasons.FromActionCode(code));
    }

    /// <summary>A code the table does not list is a plain decline, and no code gives no reason.</summary>
    [Fact]
    public void FromActionCode_UnlistedAndMissing_AreDeclinedAndNull()
    {
        Assert.Equal(PaymentFailureReason.Declined, ArcaDeclineReasons.FromActionCode(123456));
        Assert.Null(ArcaDeclineReasons.FromActionCode(null));
    }
}
