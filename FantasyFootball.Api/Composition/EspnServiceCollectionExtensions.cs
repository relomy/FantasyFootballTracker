using System.Net;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace FantasyFootball.Api.Composition;

public static class EspnServiceCollectionExtensions
{
    /// <summary>
    /// Registers the ESPN HTTP client (with cookies, HTTP/2, and Polly resilience) and the
    /// ESPN-backed provider services. Only called when Providers:Espn:Enabled is true.
    /// </summary>
    public static IServiceCollection AddEspnProvider(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Read here, not inside the handler factory, so a missing key fails the host start.
        var espnReads = ExternalApiUrls.Require(configuration, ExternalApiUrls.EspnReads);
        services
            .AddHttpClient("espn")
            .ConfigureHttpClient(http => ConfigureEspnHttpClient(http, espnReads))
            .ConfigurePrimaryHttpMessageHandler(sp => CreateEspnPrimaryHandler(sp, espnReads))
            .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(10)))
            .AddPolicyHandler(
                HttpPolicyExtensions
                    .HandleTransientHttpError()
                    .WaitAndRetryAsync(3, retry => TimeSpan.FromMilliseconds(200 * (retry + 1)))
            )
            .AddPolicyHandler(
                HttpPolicyExtensions
                    .HandleTransientHttpError()
                    .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30))
            );

        // ESPN's public player list reads through its own client: no credentials, no retries and
        // no circuit breaker, so a failing read never touches the league reads' "espn" client.
        services
            .AddHttpClient(EspnPlayerIndex.ClientName)
            .ConfigureHttpClient(http =>
            {
                http.BaseAddress = espnReads;
                http.Timeout = Timeout.InfiniteTimeSpan;
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
                new HttpClientHandler
                {
                    AutomaticDecompression = DecompressionMethods.All,
                    UseCookies = false, // public endpoint: never send ESPN credentials
                }
            )
            .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(10)));
        services.AddSingleton<IEspnPlayerIndex, EspnPlayerIndex>(); // every player's name, a day

        // Defense ranks need the league cookies but only decorate a response, so they read through
        // their own client too: no retries and no circuit breaker.
        services
            .AddHttpClient(EspnDefenseRankReader.ClientName)
            .ConfigureHttpClient(http => ConfigureEspnHttpClient(http, espnReads))
            .ConfigurePrimaryHttpMessageHandler(sp => CreateEspnCookieHandler(Options(sp)))
            .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(5)));
        services.AddSingleton<EspnDefenseRankCache>(); // each league's position ratings, an hour
        services.AddTransient<EspnDefenseRankReader>();
        services.AddTransient<INextMatchupSource, EspnNextMatchupSource>();

        services.AddTransient<IEspnClient, EspnApiClient>();
        services.AddTransient<EspnLeagueMetadata>(); // website metadata over the shared memory cache and disk
        services.AddTransient<IEspnScheduleReader, EspnScheduleReader>();
        services.AddTransient<EspnMatchupReader>();
        services.AddTransient<EspnPlayoffReader>();
        services.AddTransient<IEspnPlayerMapper, EspnPlayerMapper>();
        services.AddTransient<IFantasyProvider, EspnProvider>();
        services.AddTransient<EspnProvider>();
        services.AddSingleton<EspnPlayerPoolCache>(); // each league's free agents and waivers, 5 min
        services.AddSingleton<EspnActivityCache>(); // each league's Recent activity, 2 min
        services.AddTransient<EspnPlayerPool>();
        services.AddTransient<IProviderWaiverStatusLookup, EspnWaiverStatusLookup>();
        services.AddTransient<EspnGameStartedSignal>();

        return services;
    }

    private static void ConfigureEspnHttpClient(HttpClient http, Uri baseAddress)
    {
        http.BaseAddress = baseAddress;
        http.DefaultRequestVersion = HttpVersion.Version20;
        http.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher;

        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        if (!http.DefaultRequestHeaders.Contains("Accept-Encoding"))
            http.DefaultRequestHeaders.TryAddWithoutValidation(
                "Accept-Encoding",
                "gzip, deflate, br"
            );

        // Let Polly control timeouts; prevent double timeouts
        http.Timeout = Timeout.InfiniteTimeSpan;
    }

    private static HttpMessageHandler CreateEspnPrimaryHandler(IServiceProvider sp, Uri verifyUri)
    {
        var opts = Options(sp);
        var handler = CreateEspnCookieHandler(opts);
        LogEspnCookieConfiguration(sp, opts, handler.CookieContainer, verifyUri);

        return handler;
    }

    private static EspnOptions Options(IServiceProvider sp) =>
        sp.GetRequiredService<IOptions<EspnOptions>>().Value;

    private static HttpClientHandler CreateEspnCookieHandler(EspnOptions opts)
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            CookieContainer = new CookieContainer(),
        };

        // we call lm-api-reads.fantasy.espn.com; scope cookies to ALL *.espn.com
        const string cookieDomain = ".espn.com";
        AddEspnCookie(handler.CookieContainer, cookieDomain, "espn_s2", opts.EspnS2);
        AddEspnCookie(handler.CookieContainer, cookieDomain, "SWID", opts.Swid);

        return handler;
    }

    private static void AddEspnCookie(
        CookieContainer container,
        string domain,
        string name,
        string? value
    )
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        container.Add(
            new Cookie(name, value)
            {
                Domain = domain,
                Path = "/",
                HttpOnly = true,
                Secure = true,
            }
        );
    }

    private static void LogEspnCookieConfiguration(
        IServiceProvider sp,
        EspnOptions opts,
        CookieContainer cookies,
        Uri verifyUri
    )
    {
        try
        {
            var logger = sp.GetRequiredService<ILogger<Program>>();
            var header = cookies.GetCookieHeader(verifyUri);
            var maskedS2 = MaskCookieValue(opts.EspnS2);
            var maskedSwid = string.IsNullOrWhiteSpace(opts.Swid) ? "(null)" : "{…}";
            logger.LogInformation(
                "ESPN cookies configured: s2={S2}, swid={SWID}; header for {Host}: {Header}",
                maskedS2,
                maskedSwid,
                verifyUri.Host,
                string.IsNullOrEmpty(header) ? "(none)" : "(present)"
            );
        }
        catch (Exception ex)
        {
            sp.GetRequiredService<ILogger<Program>>().LogDebug(ex, "Unable to verify ESPN cookies");
        }
    }

    private static string MaskCookieValue(string? v)
    {
        if (string.IsNullOrEmpty(v))
        {
            return "(null)";
        }

        return v.Length <= 6 ? "***" : $"{v[..3]}…{v[^3..]}";
    }
}
