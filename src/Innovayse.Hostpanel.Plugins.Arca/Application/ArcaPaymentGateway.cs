using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.Arca.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Arca.Application;

/// <summary>
/// ArCa vPOS hosted-payment-page gateway plugin, one plugin for every bank that runs an ArCa gateway. It is the entry
/// point named in <c>plugin.json</c> and the one place that composes the Infrastructure client, since the host builds
/// the plugin from its configuration. Configured from the admin Integrations page through the <c>integration:arca:*</c>
/// settings.
/// </summary>
/// <remarks>
/// The flow: <see cref="CreatePaymentAsync"/> registers the order (<c>register.do</c>) and returns the payment page
/// address; the payer pays there and comes back to the host; the host then asks <see cref="GetStatusAsync"/>
/// (<c>getOrderStatusExtended.do</c>), and only that answer decides whether the invoice is paid, never the parameters of
/// the return address.
/// </remarks>
public sealed class ArcaPaymentGateway : PaymentGatewayBase, IPaymentCancelPlugin, IStoredCredentialPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "arca";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<ArcaPaymentGateway> _logger;

    /// <summary>HTTP client used for every gateway call.</summary>
    private readonly HttpClient _http;

    /// <summary>Shared HTTP helper that bounds the calls in time and size and checks the answering host.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>Initializes the gateway; the host builds it through its service provider.</summary>
    /// <param name="configuration">Configuration holding only this plugin's settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public ArcaPaymentGateway(
        IConfiguration configuration,
        ILogger<ArcaPaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client. Internal on purpose, so the host's service
    /// provider only ever sees the factory constructor.
    /// </summary>
    /// <param name="configuration">Configuration holding only this plugin's settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for gateway calls.</param>
    /// <param name="timeProvider">Clock that runs the deadline of every gateway call.</param>
    internal ArcaPaymentGateway(
        IConfiguration configuration,
        ILogger<ArcaPaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider timeProvider)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _pluginHttp = new PluginHttp(timeProvider);
    }

    /// <summary>
    /// Gets the numeric code of the configured currency. A currency the plugin does not offer reads as
    /// <see cref="ArcaCurrencies.UnknownNumeric"/>, which matches no invoice, so the method is not offered instead of
    /// the property throwing while the host lists payment methods.
    /// </summary>
    public string CurrencyCode =>
        ConfiguredCurrency() is { } currency ? ArcaCurrencies.ToNumeric(currency) : ArcaCurrencies.UnknownNumeric;

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The return address is not an absolute https address, or a payment that saves the card has no usable customer reference.
    /// </exception>
    /// <exception cref="InvalidOperationException">A setting is missing or malformed.</exception>
    /// <exception cref="ArcaApiException">The gateway refused the order or the call failed.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // Checked before the first call to the gateway: a registered order whose return address is unusable cannot be
        // taken back, and the payer would come back over plain text or not at all.
        if (!ArcaReturnUrl.IsAllowed(instruction.ReturnUrl))
        {
            throw new ArgumentException("The return address must be an absolute https address.", nameof(instruction));
        }

        var currency = ConfiguredCurrency()
            ?? throw new InvalidOperationException($"Arca: '{ArcaConfigKeys.Currency}' must be 051, 840, 978 or 643.");

        // A payment that saves the card is registered under the client's id, which is what makes the gateway keep it.
        var clientId = instruction.SavePaymentMethod
            ? ArcaClientIds.FromClientReference(instruction.CustomerRef ?? string.Empty)
            : null;
        var order = await CreateClient().RegisterAsync(
            new ArcaOrderRegistration(
                instruction.OrderNumber,
                instruction.AmountMinor,
                currency,
                instruction.ReturnUrl,
                instruction.Description,
                PageLanguage(instruction.Language),
                clientId),
            ct);
        return new PaymentSession(order.OrderId, order.FormUrl);
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The status could not be read, or the gateway refused the question.</exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        var status = await CreateClient().GetOrderStatusAsync(gatewayOrderId, ct);
        return status.IsUnknownOrder
            ? ArcaStatusMapper.ToUnknownOrderStatus(status)
            : ArcaStatusMapper.ToGatewayStatus(status, gatewayOrderId);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload cannot tell a retry from a second refund, as the older contract carries no refund id; the host
    /// calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountMinor);

        // refund.do answers only an error code, so the order id is the one usable reference.
        await CreateClient().RefundAsync(gatewayOrderId, amountMinor, ct);
        return gatewayOrderId;
    }

    /// <summary>
    /// Refunds a deposited order under the host's stable refund id. <c>refund.do</c> takes no idempotency key, so a
    /// repeat of a call whose answer was lost would refund twice. The order status is read first, and the refund counts
    /// as already done when the refunded total the gateway reports is at least
    /// <see cref="RefundInstruction.AlreadyRefundedMinor"/> plus <see cref="RefundInstruction.AmountMinor"/>: the host
    /// records what earlier refunds moved, so a second, smaller partial refund is told apart from a retry. Otherwise the
    /// refund is sent. A status that cannot be read throws and nothing is refunded.
    /// </summary>
    /// <param name="instruction">The order, the amount in minor units, the host's refund id and what was refunded before.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The gateway order id, the one reference <c>refund.do</c> allows; the same on a repeat.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is zero or negative, or the already refunded amount is negative.</exception>
    /// <exception cref="ArcaApiException">The status could not be read, the order is unknown, or the gateway refused the refund.</exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);

        var client = CreateClient();
        var status = await client.GetOrderStatusAsync(instruction.GatewayOrderId, ct);
        if (status.IsUnknownOrder)
        {
            throw new ArcaApiException(
                ArcaFailureKind.Gateway,
                $"{ArcaEndpoints.GetOrderStatusExtended}: the order is unknown, so there is nothing to refund.");
        }

        // A fully refunded order may report only its status and no amount block: then the whole order amount is back.
        var refundedMinor = status.RefundedMinor
            ?? (status.Code == ArcaOrderStatusCode.Refunded ? status.AmountMinor : null)
            ?? 0;

        // The gateway reports a total, not a per-refund record: reaching the earlier total plus this amount means it landed.
        if (refundedMinor >= checked(instruction.AlreadyRefundedMinor + instruction.AmountMinor))
        {
            _logger.LogInformation(
                "Arca refund {RefundId} for gateway order {GatewayOrderId} skipped: {RefundedMinor} refunded covers {AlreadyRefundedMinor} before plus {AmountMinor}",
                instruction.RefundId,
                instruction.GatewayOrderId,
                refundedMinor,
                instruction.AlreadyRefundedMinor,
                instruction.AmountMinor);
            return instruction.GatewayOrderId;
        }

        await client.RefundAsync(instruction.GatewayOrderId, instruction.AmountMinor, ct);
        return instruction.GatewayOrderId;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The order is read first: only one that is registered, held or in 3-D Secure can be reversed, and a deposited one
    /// is given back by a refund. After a refused reversal the order is read once more to tell one that is already
    /// reversed (<see cref="PaymentCancelOutcome.AlreadyCancelled"/>) from one that can no longer be reversed
    /// (<see cref="PaymentCancelOutcome.NotCancellable"/>), so a repeated cancel never fails.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is blank.</exception>
    /// <exception cref="ArcaApiException">The outcome is unknown: the gateway could not be reached or refused the credentials or the question.</exception>
    public async Task<PaymentCancelResult> CancelPaymentAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var client = CreateClient();
        var status = await client.GetOrderStatusAsync(gatewayOrderId, ct);

        // An order the gateway does not know has nothing to void.
        if (status.IsUnknownOrder)
        {
            return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
        }

        switch (status.Code)
        {
            case ArcaOrderStatusCode.AuthorizationReversed:
                return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, gatewayOrderId);
            case ArcaOrderStatusCode.Registered:
            case ArcaOrderStatusCode.PreAuthorized:
            case ArcaOrderStatusCode.AcsAuthenticationInitiated:
                break;
            default:
                // Deposited and refunded money is returned by a refund, and a declined order holds nothing.
                return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
        }

        try
        {
            await client.ReverseAsync(gatewayOrderId, ct);
            return new PaymentCancelResult(PaymentCancelOutcome.Cancelled, gatewayOrderId);
        }
        catch (ArcaApiException refusal) when (refusal.Kind == ArcaFailureKind.Gateway)
        {
            // The gateway refused. The order may have been reversed or settled since the status read, so ask once more
            // rather than guess; a transport failure or rejected credentials leave the outcome unknown and propagate.
            var after = await client.GetOrderStatusAsync(gatewayOrderId, ct);
            switch (after.Code)
            {
                case ArcaOrderStatusCode.AuthorizationReversed:
                    return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, gatewayOrderId);
                case ArcaOrderStatusCode.Registered:
                case ArcaOrderStatusCode.PreAuthorized:
                case ArcaOrderStatusCode.AcsAuthenticationInitiated:
                    // Still open, yet the gateway refused: the cause is not known, so the refusal is reported, not hidden.
                    throw;
                default:
                    // Deposited, refunded, declined or an order the gateway no longer knows: nothing left to reverse.
                    return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>The gateway keeps no customer record: the client reference is the <c>clientId</c>, so no call is made.</remarks>
    /// <exception cref="ArgumentException">The client reference is blank, too long or holds characters the gateway may not accept.</exception>
    public Task<CredentialCustomerResult> EnsureCustomerAsync(CredentialCustomerContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        var clientId = ArcaClientIds.FromClientReference(context.ClientReference);
        return Task.FromResult(new CredentialCustomerResult(clientId));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The gateway saves a card only while the payer pays for an order, never on its own, so a standalone save is not
    /// possible. The host saves a card through <see cref="PaymentInstruction.SavePaymentMethod"/> on a payment.
    /// </remarks>
    /// <exception cref="NotSupportedException">Always: the gateway cannot save a card without a payment.</exception>
    public Task<SaveMethodSession> BeginSaveMethodAsync(SaveMethodContext context, CancellationToken ct)
    {
        throw new NotSupportedException("The gateway saves a card only within a payment, not on its own.");
    }

    /// <inheritdoc/>
    /// <remarks>No session is ever opened (see <see cref="BeginSaveMethodAsync"/>), so every session id is an abandoned one.</remarks>
    public Task<SavedMethodResult> CompleteSaveMethodAsync(string sessionId, CancellationToken ct)
    {
        return Task.FromResult(new SavedMethodResult(false, null));
    }

    /// <inheritdoc/>
    public async Task<StoredChargeResult> ChargeAsync(StoredChargeInstruction instruction, CancellationToken ct)
    {
        return await CreateStoredCredentialService().ChargeAsync(instruction, ct);
    }

    /// <inheritdoc/>
    public async Task<StoredChargeLookup> FindChargeAsync(string customerRef, string idempotencyKey, CancellationToken ct)
    {
        return await CreateStoredCredentialService().FindChargeAsync(customerRef, idempotencyKey, ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SavedMethod>> ListMethodsAsync(string customerRef, CancellationToken ct)
    {
        return await CreateStoredCredentialService().ListMethodsAsync(customerRef, ct);
    }

    /// <inheritdoc/>
    public async Task SetDefaultMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await CreateStoredCredentialService().SetDefaultMethodAsync(customerRef, methodRef, ct);
    }

    /// <inheritdoc/>
    public async Task RemoveMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await CreateStoredCredentialService().RemoveMethodAsync(customerRef, methodRef, ct);
    }

    /// <summary>Builds the stored card operations on a client made from the plugin's current settings.</summary>
    /// <returns>The service.</returns>
    /// <exception cref="InvalidOperationException">A required setting is missing, or the gateway address or a switch is malformed.</exception>
    private ArcaStoredCredentialService CreateStoredCredentialService()
    {
        return new ArcaStoredCredentialService(CreateClient(), _logger, PageLanguage(null));
    }

    /// <summary>Builds an API client from the plugin's current settings.</summary>
    /// <returns>The configured API client, as the port the rest of the plugin depends on.</returns>
    /// <exception cref="InvalidOperationException">A required setting is missing, or the gateway address or a switch is malformed.</exception>
    private IArcaApi CreateClient()
    {
        var environment = IsTestMode() ? ArcaEnvironment.Test : ArcaEnvironment.Live;
        var bank = ConfiguredBank();

        // A listed bank uses only its preset, so a stale saved address can never redirect its credentials; the saved
        // addresses belong to the custom bank alone.
        var address = bank == ArcaBank.Custom
            ? GetConfig(environment == ArcaEnvironment.Test ? ArcaConfigKeys.TestBaseUrl : ArcaConfigKeys.LiveBaseUrl)
            : ArcaBankPresets.DefaultBaseUrl(bank, environment);
        if (string.IsNullOrWhiteSpace(address))
        {
            throw new InvalidOperationException($"Arca: the {environment} gateway address setting is required for a custom address.");
        }

        // The merchant password is posted to this address, so anything but an https origin without credentials is
        // refused before a request exists. The address itself is left out of the message: a pasted URL can carry a
        // credential, and the message ends up in logs.
        if (!ArcaGatewayUrl.TryParse(address, out var gateway))
        {
            throw new InvalidOperationException(
                "Arca: the gateway address must be an https origin, scheme and host only, without a path or a user name or password.");
        }

        var options = new ArcaClientOptions(gateway, Require(ArcaConfigKeys.Username), Require(ArcaConfigKeys.Password));
        return new ArcaApiClient(_http, _pluginHttp, options, _logger);
    }

    /// <summary>Reads the bank preset; an unset one means the ArCa processing center, the manifest default.</summary>
    /// <returns>The bank.</returns>
    /// <exception cref="InvalidOperationException">The stored value names no bank.</exception>
    private ArcaBank ConfiguredBank()
    {
        var value = GetConfig(ArcaConfigKeys.Bank);
        if (string.IsNullOrWhiteSpace(value))
        {
            return ArcaBank.Arca;
        }

        // Enum.TryParse also accepts a number and a comma separated list, so the value must be a defined bank and its
        // name is compared again: only a bank's own name selects it.
        var name = value.Trim();
        if (Enum.TryParse<ArcaBank>(name, ignoreCase: true, out var bank)
            && Enum.IsDefined(bank)
            && string.Equals(bank.ToString(), name, StringComparison.OrdinalIgnoreCase))
        {
            return bank;
        }

        throw new InvalidOperationException($"Arca: '{ArcaConfigKeys.Bank}' must be arca or custom.");
    }

    /// <summary>Reads the test mode switch; an unset switch means test mode, the manifest default, so a half-configured plugin moves no real money.</summary>
    /// <returns><see langword="true"/> to use the test gateway.</returns>
    /// <exception cref="InvalidOperationException">The stored value is neither true nor false.</exception>
    private bool IsTestMode()
    {
        var value = GetConfig(ArcaConfigKeys.TestMode);
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        return bool.TryParse(value, out var testMode)
            ? testMode
            : throw new InvalidOperationException($"Arca: '{ArcaConfigKeys.TestMode}' must be true or false.");
    }

    /// <summary>Reads the configured currency; an unset one means the Armenian dram.</summary>
    /// <returns>The currency, or <see langword="null"/> when the stored value is not one the plugin offers.</returns>
    private ArcaCurrency? ConfiguredCurrency()
    {
        var value = GetConfig(ArcaConfigKeys.Currency);
        if (string.IsNullOrWhiteSpace(value))
        {
            return ArcaCurrencies.Default;
        }

        return ArcaCurrencies.TryParse(value, out var currency) ? currency : null;
    }

    /// <summary>Picks the payment page language: the payer's when the page offers it, else the saved default, else Armenian.</summary>
    /// <param name="payerLanguage">The ISO 639-1 language of the payment instruction, or <see langword="null"/>.</param>
    /// <returns>The page language.</returns>
    private ArcaLanguage PageLanguage(string? payerLanguage)
    {
        if (ArcaLanguages.TryParse(payerLanguage, out var language) || ArcaLanguages.TryParse(GetConfig(ArcaConfigKeys.Language), out language))
        {
            return language;
        }

        return ArcaLanguages.Default;
    }

    /// <summary>Reads a required setting, throwing when it is not configured.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or blank.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Arca: '{key}' setting is required.")
            : value;
    }
}
