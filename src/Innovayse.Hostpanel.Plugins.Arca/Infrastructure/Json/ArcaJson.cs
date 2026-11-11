using System.Globalization;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Json;

/// <summary>
/// Lenient readers for the gateway's JSON bodies. The same field arrives as a number from one gateway and as text from
/// another (<c>errorCode</c>, <c>amount</c> and <c>currency</c> both ways), so every read accepts both.
/// </summary>
internal static class ArcaJson
{
    /// <summary>Reads a member as text, whether the gateway sent a string or a number.</summary>
    /// <param name="root">The object holding the member; anything that is not an object has no members.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when absent, blank or of another JSON kind.</returns>
    public static string? GetString(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var element))
        {
            return null;
        }

        var text = element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>Reads a member as an integer, whether the gateway sent a number or numeric text.</summary>
    /// <param name="root">The object holding the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The integer, or <see langword="null"/> when absent or not an integer.</returns>
    public static int? GetInt(JsonElement root, string name)
    {
        return int.TryParse(GetString(root, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    /// <summary>Reads a member as a 64-bit integer, whether the gateway sent a number or numeric text.</summary>
    /// <param name="root">The object holding the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The integer, or <see langword="null"/> when absent or not an integer.</returns>
    public static long? GetLong(JsonElement root, string name)
    {
        return long.TryParse(GetString(root, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    /// <summary>Reads a member that is itself an object.</summary>
    /// <param name="root">The object holding the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The nested object, or a JSON null element when absent or of another kind, which every reader above treats as empty.</returns>
    public static JsonElement GetObject(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Object
                ? element
                : default;
    }
}
