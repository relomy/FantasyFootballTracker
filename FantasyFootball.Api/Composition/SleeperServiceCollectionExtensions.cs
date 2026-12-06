using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Trending;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.Sleeper;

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
    /// schedule for the players it leaves Unknown.
    /// </summary>
    public static IServiceCollection AddGameStartedSignal(this IServiceCollection services)
    {
        services.AddTransient<SleeperScheduleGameStartedSignal>();
        services.AddTransient<IGameStartedSignal>(sp =>
        {
            IGameStartedSignal? espn = sp.GetService<EspnGameStartedSignal>();
            return new FallbackGameStartedSignal(
                espn ?? new NoGameStartedSignal(),
                sp.GetRequiredService<SleeperScheduleGameStartedSignal>()
            );
        });
        return services;
    }
}
