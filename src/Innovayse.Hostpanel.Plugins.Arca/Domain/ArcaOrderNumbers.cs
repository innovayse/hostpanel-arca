using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>
/// The merchant order number of a charge made with a stored card. It is derived from the host's idempotency key, so the
/// gateway's order number is the record of the charge: <c>getOrderStatusExtended.do</c> answers for an order number, and
/// <c>register.do</c> refuses a number it has already seen.
/// </summary>
internal static class ArcaOrderNumbers
{
    /// <summary>The letter every derived number starts with, so it can never be mistaken for a host invoice number.</summary>
    private const string Prefix = "k";

    /// <summary>The number of hexadecimal digits kept from the hash; with the prefix the number is 25 characters, the shortest limit a gateway of this family states.</summary>
    private const int HexDigits = 24;

    /// <summary>Derives the order number of a stored card charge.</summary>
    /// <param name="idempotencyKey">The host's idempotency key, opaque ASCII of at most 64 characters.</param>
    /// <returns>A 25 character number; the same for the same key.</returns>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    public static string FromIdempotencyKey(string idempotencyKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey)));
        return Prefix + hash[..HexDigits].ToLowerInvariant();
    }
}
