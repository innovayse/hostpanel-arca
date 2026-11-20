using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for saving the card within a payment: the client id on the order and the saved method on its status.</summary>
public class ArcaPaymentGatewaySaveCardTests
{
    /// <summary>A deposited order whose card the gateway saved for the client.</summary>
    private const string PaidWithBinding =
        """
        {"errorCode":"0","orderStatus":2,"authRefNum":"ref-1","amount":250000,"currency":"051",
         "paymentAmountInfo":{"depositedAmount":250000},
         "bindingInfo":{"clientId":"client-7","bindingId":"bind-1"},
         "cardAuthInfo":{"maskedPan":"411111**1111","expiration":"203012"}}
        """;

    /// <summary>Builds the instruction of a payment that asks to keep the card.</summary>
    /// <param name="save">Whether the payer ticked "save my card".</param>
    /// <param name="customerRef">The customer reference the host passes.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(bool save, string? customerRef)
    {
        return new PaymentInstruction(
            "INV42-1755850000", 250000, "https://portal.example.com/result", "Invoice #42", null, save, customerRef);
    }

    /// <summary>A payment that saves the card registers the order under the client's id.</summary>
    [Fact]
    public async Task CreatePaymentAsync_WhenSavingTheCard_RegistersTheOrderUnderTheClientId()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);

        await TestGateway.Create(handler).CreatePaymentAsync(Instruction(true, "client-7"), CancellationToken.None);

        Assert.Equal("client-7", Assert.Single(handler.Requests).Form["clientId"]);
    }

    /// <summary>A payment that does not save the card carries no client id, so the gateway keeps nothing.</summary>
    [Fact]
    public async Task CreatePaymentAsync_WhenNotSavingTheCard_SendsNoClientId()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);

        await TestGateway.Create(handler).CreatePaymentAsync(Instruction(false, "client-7"), CancellationToken.None);

        Assert.False(Assert.Single(handler.Requests).Form.ContainsKey("clientId"));
    }

    /// <summary>A payment that saves the card without a usable customer reference is refused before the gateway is called.</summary>
    /// <param name="customerRef">The missing or unusable reference.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("client 7")]
    public async Task CreatePaymentAsync_WhenSavingWithoutAUsableCustomer_ThrowsBeforeCallingTheGateway(string? customerRef)
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => TestGateway.Create(handler).CreatePaymentAsync(Instruction(true, customerRef), CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    /// <summary>A paid order whose card the gateway saved reports the saved method with the card label and expiry.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenPaidWithABinding_ReportsTheSavedMethod()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(PaidWithBinding);

        var status = await TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        var method = Assert.IsType<SavedMethod>(status.SavedMethod);
        Assert.Equal("bind-1", method.MethodRef);
        Assert.Equal("1111", method.Last4);
        Assert.Equal(12, method.ExpiryMonth);
        Assert.Equal(2030, method.ExpiryYear);
    }

    /// <summary>A paid order with no binding reports no saved method.</summary>
    [Fact]
    public async Task GetStatusAsync_WhenPaidWithoutABinding_ReportsNoSavedMethod()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Status(2, deposited: 250000));

        var status = await TestGateway.Create(handler).GetStatusAsync(ArcaSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Null(status.SavedMethod);
    }
}
