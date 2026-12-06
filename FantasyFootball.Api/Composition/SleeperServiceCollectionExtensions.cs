using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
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
    /// schedule for the players it leaves Unknown. When ESPN is enabled, Sleeper's schedule is
    /// guarded by ESPN's kickoff times, so a stale pre_game reads as Started once the game kicked off.
    /// </summary>
    public static IServiceCollection AddGameStartedSignal(this IServiceCollection services)
    {
        services.AddTransient<SleeperScheduleGameStartedSignal>();
        services.AddTransient<IGameStartedSignal>(sp =>
        {
            IGameStartedSignal? espn = sp.GetService<EspnGameStartedSignal>();
            return new FallbackGameStartedSignal(
                espn ?? new NoGameStartedSignal(),
                GuardedSchedule(sp)
            );
        });
        return services;
    }

    // Sleeper's schedule, guarded by ESPN's kickoff times when ESPN is enabled.
    private static IGameStartedSignal GuardedSchedule(IServiceProvider sp)
    {
        var schedule = sp.GetRequiredService<SleeperScheduleGameStartedSignal>();
        return sp.GetService<EspnProTeamScheduleReader>() is not { } kickoffs
            ? schedule
            : new SleeperKickoffGuardGameStartedSignal(
                schedule,
                sp.GetRequiredService<SleeperLeagueReader>(),
                sp.GetRequiredService<IPlayersCatalog>(),
                kickoffs,
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<SleeperKickoffGuardGameStartedSignal>>()
            );
    }
}
