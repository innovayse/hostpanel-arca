using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Exceptions;

/// <summary>
/// Raised for every failure of a gateway call: a refusal with an error code, a transport problem or rejected
/// credentials. It is the only exception type <see cref="ArcaApiClient"/> throws, so callers catch one type. The
/// message names the operation and the error code only; the gateway's own text is neither logged nor put in the exception.
/// </summary>
internal sealed class ArcaApiException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="message">A message naming the operation and the failure, with no gateway text.</param>
    /// <param name="innerException">The original transport or parsing exception, when there is one.</param>
    public ArcaApiException(ArcaFailureKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    /// <summary>Gets why the call failed.</summary>
    public ArcaFailureKind Kind { get; }
}
