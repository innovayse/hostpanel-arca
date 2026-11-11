namespace Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Configuration;

/// <summary>
/// Keys of the plugin's admin-configured settings, matching the <c>key</c> values declared in <c>plugin.json</c>
/// (which stays literal: it is data read by the host, not compiled C#).
/// </summary>
internal static class ArcaConfigKeys
{
    /// <summary>Key of the bank preset.</summary>
    public const string Bank = "bank";

    /// <summary>Key of the test mode switch.</summary>
    public const string TestMode = "testMode";

    /// <summary>Key of the test gateway address.</summary>
    public const string TestBaseUrl = "testBaseUrl";

    /// <summary>Key of the live gateway address.</summary>
    public const string LiveBaseUrl = "liveBaseUrl";

    /// <summary>Key of the merchant API user name.</summary>
    public const string Username = "username";

    /// <summary>Key of the merchant API password (a secret setting).</summary>
    public const string Password = "password";

    /// <summary>Key of the ISO 4217 numeric currency code.</summary>
    public const string Currency = "currency";

    /// <summary>Key of the default payment page language.</summary>
    public const string Language = "language";
}
