using System.Net;

namespace YifyApi.Extensions;

public static class LocalApiBinding
{
    public const string DefaultUrl = "http://127.0.0.1:5219";

    public static string[] ResolveUrls(string? configuredUrls)
    {
        var urls = string.IsNullOrWhiteSpace(configuredUrls)
            ? new[] { DefaultUrl }
            : configuredUrls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (urls.Length == 0 || urls.Any(url => !IsLoopbackUrl(url)))
        {
            throw new InvalidOperationException("The local API can only bind to explicit localhost or loopback HTTP(S) URLs.");
        }

        return urls;
    }

    private static bool IsLoopbackUrl(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && string.IsNullOrEmpty(uri.UserInfo)
            && uri.AbsolutePath == "/"
            && string.IsNullOrEmpty(uri.Query)
            && string.IsNullOrEmpty(uri.Fragment)
            && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip)));
    }
}
