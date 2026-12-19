using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Infrastructure.Configuration;

/// <summary>
/// The <c>ExternalApis</c> configuration section: the base addresses of the vendors this app
/// calls. Defaults live in appsettings.json, so code holds no URL literal (analyzer S1075).
/// </summary>
public static class ExternalApiUrls
{
    public const string Section = "ExternalApis";
    public const string Sleeper = "SleeperBaseUrl";
    public const string EspnReads = "EspnReadsBaseUrl";
    public const string FantasyPros = "FantasyProsBaseUrl";
    public const string FantasyFootballersWaivers = "FantasyFootballersWaiversUrl";

    /// <summary>
    /// The http(s) URL under <paramref name="key"/>, its path ending in "/" so relative requests
    /// keep the whole base path; throws naming the key if absent or invalid.
    /// </summary>
    public static Uri Require(IConfiguration configuration, string key)
    {
        var path = $"{Section}:{key}";
        var value = configuration[path];
        if (
            !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !uri.AbsolutePath.EndsWith('/')
        )
        {
            throw new InvalidOperationException(
                $"Configuration '{path}' must be an absolute http(s) URL ending in '/' (set it in appsettings.json)."
            );
        }

        return uri;
    }
}
