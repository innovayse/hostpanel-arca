using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>
/// The rules for the gateway address: the merchant password is posted to it, so it must be an https origin with a public DNS name and no
/// credentials, path, query or fragment, and the payment page the gateway answers with must be on the same host.
/// </summary>
internal static class ArcaGatewayUrl
{
    /// <summary>The last label of every name that resolves to the local machine.</summary>
    private const string LocalhostLabel = "localhost";

    /// <summary>Reads a gateway address.</summary>
    /// <param name="text">The address, from a preset or from the saved setting.</param>
    /// <param name="origin">The parsed address when the result is <see langword="true"/>; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text is an absolute https origin with no user information, path, query or fragment.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out Uri? origin)
    {
        origin = null;
        if (!Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var parsed)
            || parsed.Scheme != Uri.UriSchemeHttps
            || parsed.UserInfo.Length > 0
            || !IsPublicDnsName(parsed)
            || parsed.AbsolutePath != "/"
            || parsed.Query.Length > 0
            || parsed.Fragment.Length > 0)
        {
            return false;
        }

        origin = parsed;
        return true;
    }

    /// <summary>
    /// Tells whether the host of an address is a multi-label DNS name. An IP literal, a single label such as an internal
    /// host name, and <c>localhost</c> are refused, so the merchant password cannot be pointed at the machine the host
    /// runs on or at an internal address.
    /// </summary>
    /// <param name="address">The parsed address.</param>
    /// <returns><see langword="true"/> for a DNS name of two or more non-empty labels that is not under <c>localhost</c>.</returns>
    private static bool IsPublicDnsName(Uri address)
    {
        if (address.HostNameType != UriHostNameType.Dns)
        {
            return false;
        }

        var labels = address.Host.Split('.');
        return labels.Length >= 2
            && labels.All(label => label.Length > 0)
            && !string.Equals(labels[^1], LocalhostLabel, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells whether the payment page address the gateway returned is on the configured gateway.</summary>
    /// <param name="gateway">The configured gateway origin.</param>
    /// <param name="formUrl">The address the gateway returned for the payment page.</param>
    /// <returns><see langword="true"/> when it is an https address with no user information on the gateway's host and port.</returns>
    public static bool IsOnGateway(Uri gateway, string? formUrl)
    {
        return Uri.TryCreate(formUrl, UriKind.Absolute, out var page)
            && page.Scheme == Uri.UriSchemeHttps
            && page.UserInfo.Length == 0
            && string.Equals(page.Host, gateway.Host, StringComparison.OrdinalIgnoreCase)
            && page.Port == gateway.Port;
    }
}
