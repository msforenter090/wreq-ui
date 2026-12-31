namespace Wreq.Web.Api;

/// <summary>Where the wreq API is.</summary>
public sealed record ApiAddress(Uri BaseUrl)
{
    private const string Setting = "WreqApi:BaseUrl";

    /// <summary>The address for AI agents.</summary>
    public Uri Mcp => new(BaseUrl, "mcp");

    public static ApiAddress Read(IConfiguration configuration)
    {
        var text = configuration[Setting];

        // Without the slash at the end, the last part of the address would be replaced by the path of a request.
        return Uri.TryCreate(text?.TrimEnd('/') + "/", UriKind.Absolute, out var url) && url.Scheme is "http" or "https"
            ? new ApiAddress(url)
            : throw new InvalidOperationException(
                $"The setting {Setting} has to be the address of the wreq API, such as http://localhost:5080, and not '{text}'.");
    }
}
