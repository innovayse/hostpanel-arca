using System.Web;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Support;

/// <summary>One request the fake gateway received.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Uri">The full address the request was sent to.</param>
/// <param name="Body">The request body as text.</param>
public sealed record RecordedRequest(HttpMethod Method, Uri Uri, string Body)
{
    /// <summary>Gets the body read as form fields, one value per name.</summary>
    public IReadOnlyDictionary<string, string> Form
    {
        get
        {
            var parsed = HttpUtility.ParseQueryString(Body);
            return parsed.AllKeys.ToDictionary(key => key!, key => parsed[key]!);
        }
    }
}
