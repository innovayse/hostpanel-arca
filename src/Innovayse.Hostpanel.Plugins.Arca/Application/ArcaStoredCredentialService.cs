using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.Arca.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Arca.Application;

/// <summary>
/// The stored card operations of the gateway: listing, removing and charging the cards the gateway saved for a client.
/// Cards are filed under the client's <c>clientId</c>, which is the customer reference, and a card is saved only while the
/// payer pays for an order registered with that id, never on its own. A card is addressed by the gateway's binding id,
/// which is the method reference; because <c>unBindCard.do</c> and <c>paymentOrderBinding.do</c> take the binding id
/// alone, every operation first checks the id is one of the customer's own cards.
/// </summary>
internal sealed class ArcaStoredCredentialService
{
    /// <summary>The gateway's calls.</summary>
    private readonly IArcaApi _api;

    /// <summary>Structured logger; no client id, binding id or card detail is ever logged.</summary>
    private readonly ILogger _logger;

    /// <summary>The language the payment page of a registered order would use, which a charge without the payer never shows.</summary>
    private readonly ArcaLanguage _language;

    /// <summary>Initializes the service.</summary>
    /// <param name="api">The gateway's calls.</param>
    /// <param name="logger">Structured logger; no client id, binding id or card detail is ever logged.</param>
    /// <param name="language">The language the registered order carries.</param>
    public ArcaStoredCredentialService(IArcaApi api, ILogger logger, ArcaLanguage language)
    {
        _api = api;
        _logger = logger;
        _language = language;
    }

    /// <summary>Lists the cards saved for a client, live from the gateway.</summary>
    /// <param name="customerRef">The customer reference, which is the <c>clientId</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The saved cards; the first one the gateway lists is flagged as the default, because the gateway keeps no default.</returns>
    /// <exception cref="ArgumentException">The reference is blank.</exception>
    public async Task<IReadOnlyList<SavedMethod>> ListMethodsAsync(string customerRef, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);

        var bindings = await _api.GetBindingsAsync(customerRef, ct);
        return bindings
            .Select((b, index) => ArcaCards.ToSavedMethod(b.BindingId, b.MaskedPan, b.ExpiryDate, index == 0))
            .ToList();
    }

    /// <summary>
    /// Confirms a stored method is one of the customer's cards. The gateway keeps no default card, so nothing is sent.
    /// </summary>
    /// <param name="customerRef">The customer reference.</param>
    /// <param name="methodRef">The method reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the method is confirmed.</returns>
    /// <exception cref="ArgumentException">The method is not one of the customer's cards.</exception>
    public async Task SetDefaultMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await RequireOwnBindingAsync(customerRef, methodRef, ct);
    }

    /// <summary>Removes one of the customer's cards at the gateway.</summary>
    /// <param name="customerRef">The customer reference.</param>
    /// <param name="methodRef">The method reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the gateway removed the card.</returns>
    /// <exception cref="ArgumentException">The method is not one of the customer's cards.</exception>
    public async Task RemoveMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await RequireOwnBindingAsync(customerRef, methodRef, ct);
        await _api.UnbindCardAsync(methodRef, ct);
    }

    /// <summary>
    /// Charges a saved card. The order number is derived from the idempotency key, so a repeat of the same key first asks
    /// the gateway whether that order exists and answers its state instead of charging again. Otherwise the order is
    /// registered for the client and paid with the card. The earlier charge is looked up before the card is checked, so a
    /// retry of a key that charged still answers that charge when the card was removed since. Registering an order needs
    /// a return address, so a charge with none is declined before the gateway is called. A charge that needs the payer
    /// (a 3-D Secure step) answers the action required outcome with the order's payment page; the host resolves the
    /// settled outcome later with <see cref="FindChargeAsync"/>.
    /// </summary>
    /// <param name="instruction">The customer, method, amount, currency, invoice reference and idempotency key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the charge ended; a refusal is a declined result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The method is not one of the customer's cards, the currency is not one the plugin offers, the return address is
    /// is present but not an absolute https address, or the idempotency key is blank.
    /// </exception>
    public async Task<StoredChargeResult> ChargeAsync(StoredChargeInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (!ArcaCurrencies.TryParse(instruction.Currency, out var currency))
        {
            throw new ArgumentException("The currency is not one the plugin charges in.", nameof(instruction));
        }

        var returnUrl = instruction.ReturnUrl;
        if (returnUrl is null)
        {
            // register.do needs a return address and the host sends none when it has no public origin configured. Nothing
            // was sent to the gateway, so this is a refusal the host may rely on, not an unknown outcome.
            _logger.LogWarning(
                "Arca stored charge for invoice {Invoice} declined: the host sent no return address, which registering an order needs",
                instruction.InvoiceReference);
            return new StoredChargeResult(StoredChargeOutcome.Declined, null, null, null, null);
        }

        if (!ArcaReturnUrl.IsAllowed(returnUrl))
        {
            throw new ArgumentException("The return address must be an absolute https address.", nameof(instruction));
        }

        var orderNumber = ArcaOrderNumbers.FromIdempotencyKey(instruction.IdempotencyKey);
        var earlier = await FindByOrderNumberAsync(orderNumber, ct);
        if (earlier.Found)
        {
            return ToResult(earlier);
        }

        await RequireOwnBindingAsync(instruction.CustomerRef, instruction.MethodRef, ct);

        var order = await _api.RegisterAsync(
            new ArcaOrderRegistration(
                orderNumber,
                instruction.AmountMinor,
                currency,
                returnUrl,
                instruction.InvoiceReference,
                _language,
                instruction.CustomerRef),
            ct);

        var payment = await _api.PayWithBindingAsync(order.OrderId, instruction.MethodRef, ct);
        if (payment.NeedsPayer)
        {
            _logger.LogInformation(
                "Arca stored charge for invoice {Invoice} needs the payer to authenticate", instruction.InvoiceReference);
            return new StoredChargeResult(StoredChargeOutcome.ActionRequired, null, null, null, order.FormUrl);
        }

        if (!payment.IsAccepted)
        {
            _logger.LogWarning(
                "Arca stored charge for invoice {Invoice} was not accepted: error code {Code}",
                instruction.InvoiceReference,
                payment.ErrorCode);
            return new StoredChargeResult(StoredChargeOutcome.Declined, null, null, null, null);
        }

        return ToResult(ToLookup(await _api.GetOrderStatusAsync(order.OrderId, ct), order.OrderId));
    }

    /// <summary>Answers whether an idempotency key ever charged, and how that charge stands now.</summary>
    /// <param name="customerRef">The customer reference the charge was made for.</param>
    /// <param name="idempotencyKey">The key the charge was made with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lookup; not found only when the gateway has no order under the key's number.</returns>
    /// <exception cref="ArgumentException">The customer reference or the key is blank.</exception>
    public async Task<StoredChargeLookup> FindChargeAsync(string customerRef, string idempotencyKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);

        return await FindByOrderNumberAsync(ArcaOrderNumbers.FromIdempotencyKey(idempotencyKey), ct);
    }

    /// <summary>Refuses a method reference that is not one of the customer's own cards.</summary>
    /// <param name="customerRef">The customer reference.</param>
    /// <param name="methodRef">The method reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the card is confirmed as the customer's.</returns>
    /// <exception cref="ArgumentException">A reference is blank or the card is not one the customer saved.</exception>
    private async Task RequireOwnBindingAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(methodRef);

        var bindings = await _api.GetBindingsAsync(customerRef, ct);
        if (!bindings.Any(b => string.Equals(b.BindingId, methodRef, StringComparison.Ordinal)))
        {
            throw new ArgumentException("The method is not one of the customer's saved cards.", nameof(methodRef));
        }
    }

    /// <summary>Looks a charge up by the order number its key maps to.</summary>
    /// <param name="orderNumber">The merchant order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lookup.</returns>
    private async Task<StoredChargeLookup> FindByOrderNumberAsync(string orderNumber, CancellationToken ct)
    {
        var status = await _api.GetOrderStatusByNumberAsync(orderNumber, ct);
        return status.IsUnknownOrder
            ? new StoredChargeLookup(false, null, null, null, null, null)
            : ToLookup(status, orderNumber);
    }

    /// <summary>Maps an order status to a lookup that found the charge.</summary>
    /// <param name="status">The status of the order.</param>
    /// <param name="reference">The transaction reference to report when the gateway gives no authorization reference.</param>
    /// <returns>The lookup: succeeded for a deposited order, declined for a reversed, refunded, declined or unknown one, pending otherwise.</returns>
    private static StoredChargeLookup ToLookup(ArcaOrderStatus status, string reference)
    {
        var mapped = status.IsUnknownOrder
            ? ArcaStatusMapper.ToUnknownOrderStatus(status)
            : ArcaStatusMapper.ToGatewayStatus(status, reference);
        return mapped.State switch
        {
            GatewayPaymentState.Paid => new StoredChargeLookup(
                true, StoredChargeOutcome.Succeeded, mapped.TransactionId, mapped.AmountMinor, mapped.Currency, null),
            GatewayPaymentState.Declined => new StoredChargeLookup(true, StoredChargeOutcome.Declined, null, null, null, null),
            _ => new StoredChargeLookup(true, StoredChargeOutcome.Pending, null, null, null, null),
        };
    }

    /// <summary>Turns a found lookup into the result of the charge that made it.</summary>
    /// <param name="lookup">A lookup with <see cref="StoredChargeLookup.Found"/> set.</param>
    /// <returns>The charge result carrying the same outcome and money.</returns>
    /// <exception cref="ArgumentException">The lookup found no charge, so there is no outcome to report.</exception>
    private static StoredChargeResult ToResult(StoredChargeLookup lookup)
    {
        var outcome = lookup.Outcome
            ?? throw new ArgumentException("The lookup found no charge.", nameof(lookup));
        return new StoredChargeResult(outcome, lookup.TransactionId, lookup.AmountMinor, lookup.Currency, lookup.ActionUrl);
    }
}
