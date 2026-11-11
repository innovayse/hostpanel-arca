using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Arca.Application;
using Innovayse.Hostpanel.Plugins.Arca.Domain;
using Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests;

/// <summary>
/// Pins the manifest and the assembly to each other and to the SDK contract, because the host reads the manifest
/// before it runs any plugin code and a mismatch only shows up as a plugin that silently does not load.
/// </summary>
public class PluginManifestTests
{
    /// <summary>Reads the manifest copied beside the test assembly.</summary>
    /// <returns>The manifest root, cloned so it outlives its document.</returns>
    private static JsonElement ReadManifest()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    /// <summary>Finds one setting of the manifest by its key.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting.</returns>
    private static JsonElement Setting(string key)
    {
        return ReadManifest().GetProperty("settings").EnumerateArray().Single(s => s.GetProperty("key").GetString() == key);
    }

    /// <summary>Lists the option values of a select setting.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The option values, in the order the manifest lists them.</returns>
    private static List<string> OptionValues(string key)
    {
        return Setting(key).GetProperty("options").EnumerateArray().Select(o => o.GetProperty("value").GetString()!).ToList();
    }

    /// <summary>The manifest is version 2, a payment plugin owned by Innovayse, on the only contract level the host accepts.</summary>
    [Fact]
    public void Manifest_IsAVersion2PaymentPluginOfInnovayse()
    {
        var manifest = ReadManifest();

        Assert.Equal(2, manifest.GetProperty("manifestVersion").GetInt32());
        Assert.Equal("Payment", manifest.GetProperty("type").GetString());
        Assert.Equal("Innovayse", manifest.GetProperty("author").GetString());
        Assert.Equal("1.0", manifest.GetProperty("sdkVersion").GetString());
        Assert.Equal(ArcaPaymentGateway.PluginId, manifest.GetProperty("id").GetString());
        Assert.True(manifest.GetProperty("showInIntegrations").GetBoolean());
    }

    /// <summary>The entry point names a real type that implements the payment contract and the optional cancel capability.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePaymentGateway()
    {
        Assert.Equal(typeof(ArcaPaymentGateway).FullName, ReadManifest().GetProperty("entryPoint").GetString());
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(typeof(ArcaPaymentGateway)));
        Assert.True(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(ArcaPaymentGateway)));
    }

    /// <summary>The manifest version equals the assembly version, which the release workflow also checks against the tag.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var manifestVersion = Version.Parse(ReadManifest().GetProperty("version").GetString()!);
        var assemblyVersion = typeof(ArcaPaymentGateway).Assembly.GetName().Version!;

        Assert.Equal(manifestVersion.Major, assemblyVersion.Major);
        Assert.Equal(manifestVersion.Minor, assemblyVersion.Minor);
        Assert.Equal(manifestVersion.Build, assemblyVersion.Build);
    }

    /// <summary>The declared settings are exactly the keys the code reads, with the kinds the code relies on.</summary>
    [Fact]
    public void Manifest_SettingsMatchTheKeysTheCodeReads()
    {
        var keys = ReadManifest().GetProperty("settings").EnumerateArray().Select(s => s.GetProperty("key").GetString()!).OrderBy(k => k).ToList();
        var expected = new[]
        {
            ArcaConfigKeys.Bank,
            ArcaConfigKeys.TestMode,
            ArcaConfigKeys.TestBaseUrl,
            ArcaConfigKeys.LiveBaseUrl,
            ArcaConfigKeys.Username,
            ArcaConfigKeys.Password,
            ArcaConfigKeys.Currency,
            ArcaConfigKeys.Language,
        }.OrderBy(k => k).ToList();

        Assert.Equal(expected, keys);
        Assert.Equal("secret", Setting(ArcaConfigKeys.Password).GetProperty("type").GetString());
        Assert.Equal("boolean", Setting(ArcaConfigKeys.TestMode).GetProperty("type").GetString());
        Assert.Equal("url", Setting(ArcaConfigKeys.TestBaseUrl).GetProperty("type").GetString());
        Assert.Equal("url", Setting(ArcaConfigKeys.LiveBaseUrl).GetProperty("type").GetString());
    }

    /// <summary>Every setting kind is one the SDK defines, and the credentials are required.</summary>
    [Fact]
    public void Manifest_SettingKindsAreDefinedAndCredentialsAreRequired()
    {
        foreach (var setting in ReadManifest().GetProperty("settings").EnumerateArray())
        {
            Assert.True(Enum.TryParse<PluginSettingType>(setting.GetProperty("type").GetString(), ignoreCase: true, out _));
        }

        Assert.True(Setting(ArcaConfigKeys.Username).GetProperty("required").GetBoolean());
        Assert.True(Setting(ArcaConfigKeys.Password).GetProperty("required").GetBoolean());
    }

    /// <summary>A fresh install defaults to the ArCa preset, test mode, the dram and Armenian, which are what the code assumes for a blank setting.</summary>
    [Fact]
    public void Manifest_DefaultsMatchTheCodeDefaults()
    {
        Assert.Equal("arca", Setting(ArcaConfigKeys.Bank).GetProperty("default").GetString());
        Assert.Equal("true", Setting(ArcaConfigKeys.TestMode).GetProperty("default").GetString());
        Assert.Equal(ArcaCurrencies.ToNumeric(ArcaCurrencies.Default), Setting(ArcaConfigKeys.Currency).GetProperty("default").GetString());
        Assert.Equal(ArcaLanguages.ToWire(ArcaLanguages.Default), Setting(ArcaConfigKeys.Language).GetProperty("default").GetString());
    }

    /// <summary>The bank, currency and language options are exactly the enum values the code can read, so the manifest cannot offer a choice the code refuses.</summary>
    [Fact]
    public void Manifest_SelectOptionsAreExactlyTheEnumValues()
    {
        Assert.Equal(
            Enum.GetValues<ArcaBank>().Select(b => b.ToString().ToLowerInvariant()).OrderBy(v => v),
            OptionValues(ArcaConfigKeys.Bank).OrderBy(v => v));
        Assert.Equal(
            Enum.GetValues<ArcaCurrency>().Select(ArcaCurrencies.ToNumeric).OrderBy(v => v),
            OptionValues(ArcaConfigKeys.Currency).OrderBy(v => v));
        Assert.Equal(
            Enum.GetValues<ArcaLanguage>().Select(ArcaLanguages.ToWire).OrderBy(v => v),
            OptionValues(ArcaConfigKeys.Language).OrderBy(v => v));
    }

    /// <summary>The manifest lists the preset gateway origins and no other.</summary>
    [Fact]
    public void Manifest_ExternalOriginsAreThePresetOrigins()
    {
        var origins = ReadManifest().GetProperty("externalOrigins").EnumerateArray().Select(o => o.GetString()!).OrderBy(o => o);

        Assert.Equal(ArcaBankPresets.Origins.OrderBy(o => o), origins);
    }

    /// <summary>The host builds a plugin through its one public constructor, so exactly one may be public.</summary>
    [Fact]
    public void Gateway_HasOnePublicConstructorTheHostCanFill()
    {
        var constructor = Assert.Single(typeof(ArcaPaymentGateway).GetConstructors());

        var parameterTypes = constructor.GetParameters().Select(p => p.ParameterType).ToList();
        Assert.Contains(typeof(Microsoft.Extensions.Configuration.IConfiguration), parameterTypes);
        Assert.Contains(typeof(IHttpClientFactory), parameterTypes);
        Assert.Contains(typeof(Microsoft.Extensions.Logging.ILogger<ArcaPaymentGateway>), parameterTypes);
    }

    /// <summary>The plugin is built against the pinned SDK major, which is what the host checks.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkMajor3()
    {
        var sdk = typeof(IPaymentPlugin).Assembly.GetName();

        Assert.Equal(3, sdk.Version!.Major);
        var referenced = typeof(ArcaPaymentGateway).Assembly.GetReferencedAssemblies().Single(a => a.Name == sdk.Name);
        Assert.Equal(3, referenced.Version!.Major);
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships
    /// and is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        var manifest = ReadManifest();
        var icon = manifest.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.GetProperty("color").GetString());

        var path = Path.Combine(AppContext.BaseDirectory, icon!);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = System.Xml.Linq.XDocument.Load(path).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[] { "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set" };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(
                    attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName != "xmlns" && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
