namespace Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

/// <summary>Why a call to the gateway failed, as reported by the API client.</summary>
public enum ArcaFailureKind
{
    /// <summary>The gateway answered and refused the operation with an error code.</summary>
    Gateway = 1,

    /// <summary>The call failed on this side: no connection, a timeout, a redirect, a non-JSON body or an unexpected shape.</summary>
    Transport = 2,

    /// <summary>The gateway rejected the merchant credentials (HTTP 401). A configuration mistake, not worth retrying.</summary>
    Unauthorized = 3,
}
