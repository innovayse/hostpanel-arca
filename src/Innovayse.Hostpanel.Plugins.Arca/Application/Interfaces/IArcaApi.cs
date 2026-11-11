using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Application.Interfaces;

/// <summary>The calls this plugin makes to an ArCa gateway. The application layer depends on this port, never on the HTTP client behind it.</summary>
internal interface IArcaApi
{
    /// <summary>Registers a one-stage order (<c>register.do</c>).</summary>
    /// <param name="registration">The order to register.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The gateway's order id and the payment page address, which is on the configured gateway.</returns>
    Task<ArcaRegisteredOrder> RegisterAsync(ArcaOrderRegistration registration, CancellationToken ct);

    /// <summary>Reads the extended status of an order (<c>getOrderStatusExtended.do</c>).</summary>
    /// <param name="orderId">The gateway's order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed status. A refusal by the gateway is data on the result, not an exception: the caller maps it.</returns>
    Task<ArcaOrderStatus> GetOrderStatusAsync(string orderId, CancellationToken ct);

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
}
