using System.Text;

namespace Innovayse.Hostpanel.Plugins.Arca.Infrastructure.Configuration;

/// <summary>Connection settings for the gateway.</summary>
/// <param name="Gateway">The gateway origin, already checked to be an https origin without credentials.</param>
/// <param name="UserName">The merchant API user name.</param>
/// <param name="Password">The merchant API password.</param>
internal sealed record ArcaClientOptions(Uri Gateway, string UserName, string Password)
{
    /// <summary>Prints the members a log line may carry; the password is never written out.</summary>
    /// <param name="builder">The builder the record's <c>ToString</c> fills.</param>
    /// <returns>Always true, since members were written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Gateway = ").Append(Gateway)
            .Append(", UserName = ").Append(UserName);
        return true;
    }
}
