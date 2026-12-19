using System.Net;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Trending;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Polly;

namespace FantasyFootball.Api.Composition;

public static class SleeperServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Sleeper provider, its trending source and waiver status lookup, and the
    /// process-wide <see cref="SleeperCache"/> they share. The "Sleeper" HTTP client is Program's.
    /// </summary>
    public static IServiceCollection AddSleeperProvider(this IServiceCollection services)
    {
        services.AddSingleton<SleeperCache>();
        services.AddTransient<SleeperLeagueReader>();
        services.AddTransient<IFantasyProvider, SleeperProvider>();
        services.AddTransient<SleeperProvider>();
        services.AddTransient<ITrendingSignalSource, SleeperTrendingSignalSource>();
        services.AddTransient<IProviderWaiverStatusLookup, SleeperWaiverStatusLookup>();
        return services;
    }

    /// <summary>
    /// "Has this player's NFL game started": ESPN's player pool when ESPN is enabled, then Sleeper's
    /// schedule for the players it leaves Unknown. Sleeper's schedule is always guarded by ESPN's
    /// public kickoff times, with or without ESPN enabled, so a stale pre_game reads as Started once
    /// the game kicked off. The guard reads through its own "espn-schedule" HTTP client: no
    /// credentials, a 5 second timeout, no retries and no circuit breaker, so a failing schedule read
    /// never touches the league reads' "espn" client.
    /// </summary>
    public static IServiceCollection AddGameStartedSignal(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var espnReads = ExternalApiUrls.Require(configuration, ExternalApiUrls.EspnReads);
        services
            .AddHttpClient(EspnProTeamScheduleReader.ClientName)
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
            .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(5)));
        services.AddSingleton<EspnProTeamScheduleReader>(); // kickoff times, kept an hour
        services.AddTransient<IByeWeekSource, NflByeWeekSource>(); // byeWeek, from the same read
        services.AddTransient<SleeperScheduleGameStartedSignal>();
        services.AddTransient<SleeperKickoffGuardGameStartedSignal>(sp =>
            new(
                sp.GetRequiredService<SleeperScheduleGameStartedSignal>(),
                sp.GetRequiredService<SleeperLeagueReader>(),
                sp.GetRequiredService<IPlayersCatalog>(),
                sp.GetRequiredService<EspnProTeamScheduleReader>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<SleeperKickoffGuardGameStartedSignal>>()
            )
        );
        services.AddTransient<IGameStartedSignal>(sp =>
        {
            IGameStartedSignal? espn = sp.GetService<EspnGameStartedSignal>();
            return new FallbackGameStartedSignal(
                espn ?? new NoGameStartedSignal(),
                sp.GetRequiredService<SleeperKickoffGuardGameStartedSignal>()
            );
        });
        return services;
    }
}
