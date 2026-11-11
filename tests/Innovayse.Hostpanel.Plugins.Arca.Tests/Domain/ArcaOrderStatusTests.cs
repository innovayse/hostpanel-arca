using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for <see cref="ArcaOrderStatus"/>: how an error code and a status number are classified.</summary>
public class ArcaOrderStatusTests
{
    /// <summary>Builds a status with the given error code and order status and nothing else.</summary>
    /// <param name="errorCode">The error code.</param>
    /// <param name="orderStatus">The raw order status.</param>
    /// <returns>The status.</returns>
    private static ArcaOrderStatus Status(int errorCode, int? orderStatus = null)
    {
        return new ArcaOrderStatus(errorCode, orderStatus, null, null, null, null, null);
    }

    /// <summary>Error code zero is success and nothing else is.</summary>
    [Fact]
    public void IsSuccess_IsTrueOnlyForCodeZero()
    {
        Assert.True(Status(0).IsSuccess);
        Assert.False(Status(5).IsSuccess);
    }

    /// <summary>Both the documented and the observed code for an unknown order id are an unknown order.</summary>
    /// <param name="errorCode">The error code.</param>
    /// <param name="expected">Whether it means an unknown order.</param>
    [Theory]
    [InlineData(6, true)]
    [InlineData(9500, true)]
    [InlineData(0, false)]
    [InlineData(7, false)]
    public void IsUnknownOrder_RecognisesBothCodes(int errorCode, bool expected)
    {
        Assert.Equal(expected, Status(errorCode).IsUnknownOrder);
    }

    /// <summary>A status number the plugin knows is a code, and one it does not know, or none, is not.</summary>
    [Fact]
    public void Code_IsNullForAnUnknownOrMissingNumber()
    {
        Assert.Equal(ArcaOrderStatusCode.Deposited, Status(0, 2).Code);
        Assert.Null(Status(0, 42).Code);
        Assert.Null(Status(0).Code);
    }
}
