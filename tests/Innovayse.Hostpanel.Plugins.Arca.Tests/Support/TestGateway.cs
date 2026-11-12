using Innovayse.Hostpanel.Plugins.Arca.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

/// <summary>Builds the gateway under test, wired to a fake ArCa gateway and in-memory settings.</summary>
internal static class TestGateway
{
    /// <summary>The API password every test configures; tests assert it never leaks into a message or a log line.</summary>
    public const string Password = "s3cret-pw";

    /// <summary>Builds a configuration holding valid settings, with the given keys replaced or removed.</summary>
    /// <param name="overrides">Setting keys (without the plugin prefix) mapped to a value; a null value removes the setting.</param>
    /// <returns>The configuration the host would hand the plugin.</returns>
    public static IConfiguration BuildConfig(Dictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["integration:arca:username"] = "api-user",
            ["integration:arca:password"] = Password,
        };

        foreach (var (key, value) in overrides ?? [])
        {
            values[$"integration:arca:{key}"] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    /// <summary>Builds a gateway whose HTTP calls reach the given fake ArCa gateway.</summary>
    /// <param name="handler">The fake ArCa gateway.</param>
    /// <param name="overrides">Setting keys (without the plugin prefix) mapped to a value; a null value removes the setting.</param>
    /// <param name="logger">The logger to use; a logger that discards everything when omitted.</param>
    /// <returns>The gateway under test.</returns>
    public static ArcaPaymentGateway Create(
        FakeHttpMessageHandler handler,
        Dictionary<string, string?>? overrides = null,
        ILogger<ArcaPaymentGateway>? logger = null)
    {
        return new ArcaPaymentGateway(
            BuildConfig(overrides),
            logger ?? NullLogger<ArcaPaymentGateway>.Instance,
            new HttpClient(handler),
            TimeProvider.System);
    }
}
