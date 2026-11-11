namespace Innovayse.Hostpanel.Plugins.Arca.Domain.Enums;

/// <summary>Which of a gateway's two environments the plugin talks to, decided by the <c>testMode</c> setting.</summary>
public enum ArcaEnvironment
{
    /// <summary>The test gateway: no real money moves.</summary>
    Test = 1,

    /// <summary>The live gateway: real money moves.</summary>
    Live = 2,
}
