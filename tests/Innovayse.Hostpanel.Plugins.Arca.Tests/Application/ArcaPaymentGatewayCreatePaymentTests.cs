using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Application;

/// <summary>Tests for creating a payment: what is registered, where, and what the payer is sent to.</summary>
public class ArcaPaymentGatewayCreatePaymentTests
{
    /// <summary>A valid instruction with an https return address.</summary>
    private static readonly PaymentInstruction Instruction =
        new("INV42-1755850000", 250000, "https://portal.example.com/payment/result?invoice=42", "Invoice #42", null);

    /// <summary>The order is registered on the test gateway with the credentials, the amount in minor units and the dram, and the payer gets the gateway page.</summary>
    [Fact]
    public async Task CreatePaymentAsync_RegistersTheOrderAndReturnsThePaymentPage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);

        var session = await TestGateway.Create(handler).CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(ArcaSamples.OrderId, session.GatewayOrderId);
        Assert.Equal(ArcaSamples.FormUrl, session.RedirectUrl);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(ArcaSamples.TestGateway + "/payment/rest/register.do", request.Uri.AbsoluteUri);
        var form = request.Form;
        Assert.Equal("api-user", form["userName"]);
        Assert.Equal(TestGateway.Password, form["password"]);
        Assert.Equal("INV42-1755850000", form["orderNumber"]);
        Assert.Equal("250000", form["amount"]);
        Assert.Equal("051", form["currency"]);
        Assert.Equal("https://portal.example.com/payment/result?invoice=42", form["returnUrl"]);
        Assert.Equal("Invoice #42", form["description"]);
        Assert.Equal("hy", form["language"]);
    }

    /// <summary>The configured currency is sent as its numeric code.</summary>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheConfiguredCurrency()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);
        var gateway = TestGateway.Create(handler, new Dictionary<string, string?> { ["currency"] = "840" });

        await gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("840", Assert.Single(handler.Requests).Form["currency"]);
    }

    /// <summary>The payer language wins, then the saved default, then Armenian.</summary>
    /// <param name="payerLanguage">The language of the instruction.</param>
    /// <param name="savedLanguage">The saved default language.</param>
    /// <param name="expected">The language sent to the gateway.</param>
    [Theory]
    [InlineData("ru", "en", "ru")]
    [InlineData("de", "en", "en")]
    [InlineData(null, "ru", "ru")]
    [InlineData(null, null, "hy")]
    [InlineData("xx", "yy", "hy")]
    public async Task CreatePaymentAsync_PicksThePageLanguage(string? payerLanguage, string? savedLanguage, string expected)
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Registered);
        var gateway = TestGateway.Create(handler, new Dictionary<string, string?> { ["language"] = savedLanguage });

        await gateway.CreatePaymentAsync(Instruction with { Language = payerLanguage }, CancellationToken.None);

        Assert.Equal(expected, Assert.Single(handler.Requests).Form["language"]);
    }

    /// <summary>A return address that is not https is refused before the gateway is called.</summary>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAReturnAddressThatIsNotHttps()
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAsync<ArgumentException>(() => TestGateway.Create(handler)
            .CreatePaymentAsync(Instruction with { ReturnUrl = "http://portal.example.com/result" }, CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    /// <summary>An error code from the gateway is a gateway failure that carries the code and neither the password nor the gateway text.</summary>
    [Fact]
    public async Task CreatePaymentAsync_WhenTheGatewayRefuses_ThrowsWithTheCodeOnly()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson(ArcaSamples.Error(1));

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Gateway, ex.Kind);
        Assert.Contains("gateway error 1", ex.Message);
        Assert.DoesNotContain(TestGateway.Password, ex.Message);
        Assert.DoesNotContain("Vendor text", ex.Message);
    }

    /// <summary>An HTTP failure whose body names no error code is a transport failure, not a refusal and not a session.</summary>
    [Fact]
    public async Task CreatePaymentAsync_WhenAnHttpFailureNamesNoErrorCode_IsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("{\"message\":\"Merchant blocked\",\"code\":\"9001\"}", HttpStatusCode.InternalServerError);

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
        Assert.DoesNotContain("Merchant blocked", ex.Message);
    }

    /// <summary>A payment page on another host is not handed to the payer.</summary>
    [Fact]
    public async Task CreatePaymentAsync_WhenThePageIsOffTheGateway_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("{\"orderId\":\"x\",\"formUrl\":\"https://evil.example.com/pay\"}");

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
    }

    /// <summary>An answer with no order id is a transport failure, not a session with an empty id.</summary>
    [Fact]
    public async Task CreatePaymentAsync_WhenTheAnswerHasNoOrderId_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        handler.EnqueueJson("{\"formUrl\":\"" + ArcaSamples.FormUrl + "\"}");

        var ex = await Assert.ThrowsAsync<ArcaApiException>(
            () => TestGateway.Create(handler).CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(ArcaFailureKind.Transport, ex.Kind);
    }
}
