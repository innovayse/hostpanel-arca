using System.Globalization;
using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Arca.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Json;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Arca.Infrastructure;

/// <summary>
/// Low-level HTTP client for an ArCa gateway's merchant REST API. Every operation is a form-encoded POST that carries
/// the merchant credentials; answers are read leniently (see <see cref="ArcaJson"/>) and a failure body is read the
/// same way as a success body, because a gateway may answer a refusal with an HTTP failure status.
/// </summary>
internal sealed class ArcaApiClient : IArcaApi
{
    /// <summary>The longest description the gateway accepts, in UTF-16 code units; a longer text is cut rather than refused.</summary>
    private const int MaxDescriptionLength = 99;

    /// <summary>The largest answer read, in bytes; the gateway's answers are small JSON objects.</summary>
    private const int MaxResponseBytes = 1024 * 1024;

    /// <summary>The lowest HTTP status that is a redirect.</summary>
    private const int RedirectStatusMin = 300;

    /// <summary>The highest HTTP status that is a redirect.</summary>
    private const int RedirectStatusMax = 399;

    /// <summary>Characters the gateway's request encoding cannot carry, which are removed from descriptions.</summary>
    private static readonly char[] ForbiddenDescriptionChars = ['%', '+', '\r', '\n'];

    /// <summary>The deadline for one call, from sending the request to the last byte of the answer.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>HTTP client used for every request.</summary>
    private readonly HttpClient _http;

    /// <summary>Sends the calls under a deadline, reads the answers bounded and checks where they came from.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>Gateway address and merchant credentials.</summary>
    private readonly ArcaClientOptions _options;

    /// <summary>Structured logger; credentials are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every request.</param>
    /// <param name="pluginHttp">Sends the calls under a deadline and reads the answers bounded.</param>
    /// <param name="options">Gateway address and merchant credentials.</param>
    /// <param name="logger">Structured logger; credentials are never logged.</param>
    public ArcaApiClient(HttpClient http, PluginHttp pluginHttp, ArcaClientOptions options, ILogger logger)
    {
        _http = http;
        _pluginHttp = pluginHttp;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The gateway refused the order, answered something unreadable, or named a payment page that is not on the configured gateway.</exception>
    public async Task<ArcaRegisteredOrder> RegisterAsync(ArcaOrderRegistration registration, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.OrderNumber] = registration.OrderNumber;
        fields[ArcaFields.Amount] = registration.AmountMinor.ToString(CultureInfo.InvariantCulture);
        fields[ArcaFields.Currency] = ArcaCurrencies.ToNumeric(registration.Currency);
        fields[ArcaFields.ReturnUrl] = registration.ReturnUrl;
        fields[ArcaFields.Language] = ArcaLanguages.ToWire(registration.Language);

        if (registration.ClientId is not null)
        {
            fields[ArcaFields.ClientId] = registration.ClientId;
        }

        var description = SanitizeDescription(registration.Description);
        if (description is not null)
        {
            fields[ArcaFields.Description] = description;
        }

        using var doc = await PostAsync(ArcaEndpoints.Register, fields, ct);
        var root = doc.RootElement;

        // A successful registration may carry no error code at all, so only a code that is present and not success refuses.
        ThrowOnError(root, ArcaEndpoints.Register);

        var orderId = ArcaJson.GetString(root, ArcaFields.OrderId);
        var formUrl = ArcaJson.GetString(root, ArcaFields.FormUrl);
        if (orderId is null || formUrl is null)
        {
            throw new ArcaApiException(
                ArcaFailureKind.Transport, $"{ArcaEndpoints.Register}: the answer carried no order id or payment page address.");
        }

        // The payer is redirected to this address, so an answer that points anywhere but the configured gateway is
        // refused here instead of sending the payer to a foreign page.
        if (!ArcaGatewayUrl.IsOnGateway(_options.Gateway, formUrl))
        {
            throw new ArcaApiException(
                ArcaFailureKind.Transport,
                $"{ArcaEndpoints.Register}: the payment page address is not on the configured gateway.");
        }

        _logger.LogInformation(
            "Arca order registered: merchant order number {OrderNumber} -> gateway order {GatewayOrderId}",
            registration.OrderNumber,
            orderId);
        return new ArcaRegisteredOrder(orderId, formUrl);
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">
    /// The call failed on the transport, the credentials were rejected, the answer was unreadable (a status answer that
    /// names no error code and no <c>orderStatus</c> says nothing about the order), or the gateway refused the question
    /// with an error code other than an unknown order.
    /// </exception>
    public async Task<ArcaOrderStatus> GetOrderStatusAsync(string orderId, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.OrderId] = orderId;
        return await ReadOrderStatusAsync(fields, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The status could not be read, as for <see cref="GetOrderStatusAsync"/>.</exception>
    public async Task<ArcaOrderStatus> GetOrderStatusByNumberAsync(string orderNumber, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.OrderNumber] = orderNumber;
        return await ReadOrderStatusAsync(fields, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The gateway refused the list or the call failed.</exception>
    public async Task<IReadOnlyList<ArcaBinding>> GetBindingsAsync(string clientId, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.ClientId] = clientId;

        using var doc = await PostAsync(ArcaEndpoints.GetBindings, fields, ct);
        ThrowOnError(doc.RootElement, ArcaEndpoints.GetBindings);

        var bindings = new List<ArcaBinding>();
        if (doc.RootElement.TryGetProperty(ArcaFields.Bindings, out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
            {
                var bindingId = ArcaJson.GetString(item, ArcaFields.BindingId);
                if (bindingId is not null)
                {
                    bindings.Add(new ArcaBinding(
                        bindingId,
                        ArcaJson.GetString(item, ArcaFields.MaskedPan),
                        ArcaJson.GetString(item, ArcaFields.ExpiryDate)));
                }
            }
        }

        return bindings;
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The gateway refused to remove the card or the call failed.</exception>
    public async Task UnbindCardAsync(string bindingId, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.BindingId] = bindingId;

        using var doc = await PostAsync(ArcaEndpoints.UnbindCard, fields, ct);
        RequireSuccess(doc.RootElement, ArcaEndpoints.UnbindCard);
        _logger.LogInformation("Arca saved card removed");
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The call failed on the transport or the answer was unreadable.</exception>
    public async Task<ArcaBindingPayment> PayWithBindingAsync(string orderId, string bindingId, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.MdOrder] = orderId;
        fields[ArcaFields.BindingId] = bindingId;

        using var doc = await PostAsync(ArcaEndpoints.PaymentOrderBinding, fields, ct);
        var code = ReadErrorCode(doc.RootElement) ?? (int)ArcaErrorCode.Success;
        if (code != (int)ArcaErrorCode.Success)
        {
            _logger.LogWarning("Arca {Endpoint} answered error code {Code}", ArcaEndpoints.PaymentOrderBinding, code);
        }

        return new ArcaBindingPayment(code, ArcaJson.GetString(doc.RootElement, ArcaFields.AcsUrl) is not null);
    }

    /// <summary>
    /// Reads the status an order answers with: an unknown order is data, and any other error code is a refusal of the
    /// question, which must not read as "unpaid".
    /// </summary>
    /// <param name="fields">The request fields naming the order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed status, a success or an unknown order.</returns>
    /// <exception cref="ArcaApiException">The call failed, the answer was unreadable or named another error code.</exception>
    private async Task<ArcaOrderStatus> ReadOrderStatusAsync(Dictionary<string, string> fields, CancellationToken ct)
    {
        using var doc = await PostAsync(ArcaEndpoints.GetOrderStatusExtended, fields, ct);
        var root = doc.RootElement;
        var errorCode = ReadErrorCode(root);
        var orderStatus = ArcaJson.GetInt(root, ArcaFields.OrderStatus);

        // Only a failing error code may come without an order status. A success with none, or an answer with neither,
        // would read as "not paid yet" and could hide a refund that already landed.
        if (orderStatus is null && (errorCode is null || errorCode == (int)ArcaErrorCode.Success))
        {
            throw new ArcaApiException(
                ArcaFailureKind.Transport, $"{ArcaEndpoints.GetOrderStatusExtended}: the answer carried no order status.");
        }

        var amounts = ArcaJson.GetObject(root, ArcaFields.PaymentAmountInfo);
        var card = ArcaJson.GetObject(root, ArcaFields.CardAuthInfo);
        var status = new ArcaOrderStatus(
            ErrorCode: errorCode ?? (int)ArcaErrorCode.Success,
            OrderStatus: orderStatus,
            AuthRefNum: ArcaJson.GetString(root, ArcaFields.AuthRefNum),
            AmountMinor: ArcaJson.GetLong(root, ArcaFields.Amount),
            DepositedMinor: ArcaJson.GetLong(amounts, ArcaFields.DepositedAmount),
            RefundedMinor: ArcaJson.GetLong(amounts, ArcaFields.RefundedAmount),
            Currency: ArcaJson.GetString(root, ArcaFields.Currency),
            BindingId: ArcaJson.GetString(ArcaJson.GetObject(root, ArcaFields.BindingInfo), ArcaFields.BindingId),
            MaskedPan: ArcaJson.GetString(card, ArcaFields.MaskedPan),
            Expiration: ArcaJson.GetString(card, ArcaFields.Expiration),
            ActionCode: ArcaJson.GetInt(root, ArcaFields.ActionCode));
        if (status.IsSuccess || status.IsUnknownOrder)
        {
            return status;
        }

        // The gateway's own text is never read; the code is what an operator looks up.
        _logger.LogWarning(
            "Arca {Endpoint} answered error code {Code}", ArcaEndpoints.GetOrderStatusExtended, status.ErrorCode);
        throw new ArcaApiException(
            ArcaFailureKind.Gateway,
            $"{ArcaEndpoints.GetOrderStatusExtended}: gateway error {status.ErrorCode.ToString(CultureInfo.InvariantCulture)}.");
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The gateway refused the refund or the call failed.</exception>
    public async Task RefundAsync(string orderId, long amountMinor, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.OrderId] = orderId;
        fields[ArcaFields.Amount] = amountMinor.ToString(CultureInfo.InvariantCulture);

        using var doc = await PostAsync(ArcaEndpoints.Refund, fields, ct);
        RequireSuccess(doc.RootElement, ArcaEndpoints.Refund);
        _logger.LogInformation(
            "Arca refund accepted for gateway order {GatewayOrderId}, amount {AmountMinor}", orderId, amountMinor);
    }

    /// <inheritdoc/>
    /// <exception cref="ArcaApiException">The gateway refused the reversal, for example because the order can no longer be reversed, or the call failed.</exception>
    public async Task ReverseAsync(string orderId, CancellationToken ct)
    {
        var fields = CredentialedFields();
        fields[ArcaFields.OrderId] = orderId;

        using var doc = await PostAsync(ArcaEndpoints.Reverse, fields, ct);
        RequireSuccess(doc.RootElement, ArcaEndpoints.Reverse);
        _logger.LogInformation("Arca reverse accepted for gateway order {GatewayOrderId}", orderId);
    }

    /// <summary>Removes the characters the gateway forbids and cuts the text to <see cref="MaxDescriptionLength"/> code units, never through a surrogate pair.</summary>
    /// <param name="description">The raw description, possibly <see langword="null"/>.</param>
    /// <returns>The cleaned text, or <see langword="null"/> when nothing is left.</returns>
    internal static string? SanitizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var cleaned = new string(description.Where(c => !char.IsControl(c) && !ForbiddenDescriptionChars.Contains(c)).ToArray()).Trim();
        if (cleaned.Length == 0)
        {
            return null;
        }

        if (cleaned.Length <= MaxDescriptionLength)
        {
            return cleaned;
        }

        // A cut between the two halves of a surrogate pair would leave a lone half, which is not valid text; step
        // back so the whole character is dropped instead.
        var end = char.IsHighSurrogate(cleaned[MaxDescriptionLength - 1]) ? MaxDescriptionLength - 1 : MaxDescriptionLength;
        return cleaned[..end];
    }

    /// <summary>Starts a request with the merchant credentials.</summary>
    /// <returns>The fields, which the caller adds to.</returns>
    private Dictionary<string, string> CredentialedFields()
    {
        return new Dictionary<string, string>
        {
            [ArcaFields.UserName] = _options.UserName,
            [ArcaFields.Password] = _options.Password,
        };
    }

    /// <summary>Reads the error code of an answer.</summary>
    /// <param name="root">The parsed answer.</param>
    /// <returns>The code, or <see langword="null"/> when the answer carries none.</returns>
    private static int? ReadErrorCode(JsonElement root)
    {
        return ArcaJson.GetInt(root, ArcaFields.ErrorCode);
    }

    /// <summary>Throws when the answer carries an error code other than success.</summary>
    /// <param name="root">The parsed answer.</param>
    /// <param name="endpoint">The operation, for the message and the log.</param>
    /// <exception cref="ArcaApiException">The answer names a failing error code.</exception>
    private void ThrowOnError(JsonElement root, string endpoint)
    {
        var code = ReadErrorCode(root);
        if (code is null || code == (int)ArcaErrorCode.Success)
        {
            return;
        }

        // Only the code is logged and reported: the gateway's own message text is a vendor response body.
        _logger.LogWarning("Arca {Endpoint} answered error code {Code}", endpoint, code);
        throw new ArcaApiException(
            ArcaFailureKind.Gateway, $"{endpoint}: gateway error {code.Value.ToString(CultureInfo.InvariantCulture)}.");
    }

    /// <summary>Throws unless the answer states the success code, so an empty answer never counts as an accepted refund or reversal.</summary>
    /// <param name="root">The parsed answer.</param>
    /// <param name="endpoint">The operation, for the message and the log.</param>
    /// <exception cref="ArcaApiException">The answer names a failing error code or carries none.</exception>
    private void RequireSuccess(JsonElement root, string endpoint)
    {
        ThrowOnError(root, endpoint);
        if (ReadErrorCode(root) is null)
        {
            throw new ArcaApiException(ArcaFailureKind.Gateway, $"{endpoint}: the answer carried no error code.");
        }
    }

    /// <summary>
    /// Refuses a redirect. Every call carries the merchant credentials in its body, and a redirect (HTTP 307 and 308
    /// replay the body) would hand them to whatever address the answer names. The host does not follow redirects, so
    /// the answer reaches this code as it is and is refused here.
    /// </summary>
    /// <param name="endpoint">The operation, for the message.</param>
    /// <param name="response">The answer.</param>
    /// <exception cref="ArcaApiException">The answer is a redirect.</exception>
    private static void RefuseRedirect(string endpoint, HttpResponseMessage response)
    {
        var status = (int)response.StatusCode;
        if (status is >= RedirectStatusMin and <= RedirectStatusMax)
        {
            throw new ArcaApiException(
                ArcaFailureKind.Transport,
                $"{endpoint}: the gateway answered with a redirect (HTTP {status}), which is refused for a call that "
                + "carries credentials.");
        }
    }

    /// <summary>Maps a failure of the shared HTTP helper to the plugin's own exception, in one place.</summary>
    /// <param name="endpoint">The operation, for the message and the log.</param>
    /// <param name="fault">The helper's exception.</param>
    /// <returns>The exception to throw.</returns>
    private ArcaApiException ToApiException(string endpoint, PluginHttpException fault)
    {
        if (fault.Fault == PluginHttpFault.UnexpectedHost)
        {
            _logger.LogWarning("Arca {Endpoint} was redirected to another address; the answer is refused", endpoint);
        }

        var message = fault.Fault switch
        {
            PluginHttpFault.UnexpectedHost =>
                $"{endpoint}: the request was redirected to another address, which is refused for a call that "
                + "carries credentials.",
            PluginHttpFault.TooLarge => $"{endpoint}: the gateway answer was larger than the limit.",
            PluginHttpFault.TimedOut => $"{endpoint}: the request to the gateway timed out.",
            PluginHttpFault.Transport => $"{endpoint}: request to the gateway failed.",
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault.Fault, "Unknown HTTP fault."),
        };
        return new ArcaApiException(ArcaFailureKind.Transport, message, innerException: fault);
    }

    /// <summary>Posts form fields to an operation and parses the JSON answer.</summary>
    /// <param name="endpoint">The operation name below the REST path.</param>
    /// <param name="fields">The form fields to send.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed answer; the caller owns its disposal.</returns>
    /// <exception cref="ArcaApiException">
    /// The request failed, timed out, was rejected for its credentials (HTTP 401), or the answer was not a JSON
    /// object. A cancellation the caller asked for through <paramref name="ct"/> propagates unchanged.
    /// </exception>
    private async Task<JsonDocument> PostAsync(string endpoint, Dictionary<string, string> fields, CancellationToken ct)
    {
        var url = new Uri($"{_options.Gateway.GetLeftPart(UriPartial.Authority)}/{ArcaEndpoints.BasePath}/{endpoint}");
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(fields),
        };

        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            RefuseRedirect(endpoint, response);
            PluginHttp.EnsureFinalHost(response, url);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new ArcaApiException(
                    ArcaFailureKind.Unauthorized, $"{endpoint}: the gateway rejected the merchant credentials.");
            }

            // No EnsureSuccessStatusCode: a gateway may answer a business outcome, such as an unknown order id, with
            // an HTTP failure status and a JSON body that names it. The body is the verdict when there is one.
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(bytes);
            }
            catch (JsonException ex)
            {
                throw new ArcaApiException(
                    ArcaFailureKind.Transport,
                    $"{endpoint}: gateway answer was not valid JSON (HTTP {(int)response.StatusCode}).",
                    innerException: ex);
            }

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                doc.Dispose();
                throw new ArcaApiException(
                    ArcaFailureKind.Transport,
                    $"{endpoint}: gateway answer was not a JSON object (HTTP {(int)response.StatusCode}).");
            }

            // An HTTP failure is a verdict only when the body names an error code; otherwise it is a gateway or proxy
            // fault that says nothing about the order.
            if (!response.IsSuccessStatusCode && ReadErrorCode(doc.RootElement) is null)
            {
                doc.Dispose();
                throw new ArcaApiException(
                    ArcaFailureKind.Transport,
                    $"{endpoint}: the gateway answered HTTP {(int)response.StatusCode} with no error code.");
            }

            return doc;
        }
        catch (PluginHttpException ex)
        {
            throw ToApiException(endpoint, ex);
        }
    }
}
