using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Application.Interfaces;

/// <summary>The calls this plugin makes to an ArCa gateway. The application layer depends on this port, never on the HTTP client behind it.</summary>
internal interface IArcaApi
{
    /// <summary>Registers a one-stage order (<c>register.do</c>).</summary>
    /// <param name="registration">The order to register; a client id in it asks the gateway to keep the payer's card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The gateway's order id and the payment page address, which is on the configured gateway.</returns>
    Task<ArcaRegisteredOrder> RegisterAsync(ArcaOrderRegistration registration, CancellationToken ct);

    /// <summary>Reads the extended status of an order by the gateway's order id (<c>getOrderStatusExtended.do</c>).</summary>
    /// <param name="orderId">The gateway's order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The parsed status: a success or an unknown order, which the caller tells apart with
    /// <see cref="ArcaOrderStatus.IsUnknownOrder"/>. Any other error code is a refusal of the question and throws.
    /// </returns>
    Task<ArcaOrderStatus> GetOrderStatusAsync(string orderId, CancellationToken ct);

    /// <summary>Reads the extended status of an order by the merchant's order number (<c>getOrderStatusExtended.do</c>).</summary>
    /// <param name="orderNumber">The merchant order number the order was registered under.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed status, read the same way as <see cref="GetOrderStatusAsync"/>.</returns>
    Task<ArcaOrderStatus> GetOrderStatusByNumberAsync(string orderNumber, CancellationToken ct);

    /// <summary>Refunds a deposited order, fully or partially (<c>refund.do</c>).</summary>
    /// <param name="orderId">The gateway's order id.</param>
    /// <param name="amountMinor">The amount to give back, in minor units.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the gateway accepted the refund.</returns>
    Task RefundAsync(string orderId, long amountMinor, CancellationToken ct);

    /// <summary>Reverses an order that is not settled, releasing the whole amount (<c>reverse.do</c>).</summary>
    /// <param name="orderId">The gateway's order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the gateway reversed the order.</returns>
    Task ReverseAsync(string orderId, CancellationToken ct);

    /// <summary>Lists the cards a client has saved (<c>getBindings.do</c>).</summary>
    /// <param name="clientId">The <c>clientId</c> the cards are filed under.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The saved cards.</returns>
    Task<IReadOnlyList<ArcaBinding>> GetBindingsAsync(string clientId, CancellationToken ct);

    /// <summary>Removes a saved card (<c>unBindCard.do</c>).</summary>
    /// <param name="bindingId">The gateway's id of the saved card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the gateway removed the card.</returns>
    Task UnbindCardAsync(string bindingId, CancellationToken ct);

    /// <summary>Pays a registered order with a saved card, without the payer (<c>paymentOrderBinding.do</c>).</summary>
    /// <param name="orderId">The gateway's order id.</param>
    /// <param name="bindingId">The gateway's id of the saved card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the gateway answered; a refusal is data on the result, not an exception.</returns>
    Task<ArcaBindingPayment> PayWithBindingAsync(string orderId, string bindingId, CancellationToken ct);
}
