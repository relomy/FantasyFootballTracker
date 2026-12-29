using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Api.Tests;

public sealed partial class ApiTestFactory
{
    /// <summary>
    /// ESPN's position ratings as the stubbed "espn-ranks" client serves them. Null answers 404.
    /// </summary>
    public EspnScheduleStub EspnRanks { get; init; } = new();

    private void ConfigureDefenseRankStub(IServiceCollection services)
    {
        ConfigureNextMatchupStub(services);
        services
            .AddHttpClient(EspnDefenseRankReader.ClientName)
            .ConfigureHttpClient(http => http.BaseAddress ??= new Uri("https://espn.test/"))
            .ConfigurePrimaryHttpMessageHandler(() => EspnRanks)
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
    }

    private static EspnProvider CreateEspnProvider(IServiceProvider sp, ApiTestFactory factory)
    {
        var client = new FakeEspnClient(factory);
        return new(
            client,
            new EspnLeagueMetadata(
                client,
                sp.GetRequiredService<IMemoryCache>(),
                sp.GetRequiredService<IAppDataPathProvider>()
            ),
            Options.Create(new EspnOptions { EspnS2 = "", Swid = "" }),
            new EspnPlayerMapper(
                sp.GetRequiredService<IPlayerIdCrosswalk>(),
                sp.GetRequiredService<IPlayerResolver>(),
                NullLogger<EspnPlayerMapper>.Instance
            ),
            new EspnActivityCache(factory.Clock),
            new EspnMatchupReader(
                new NoEspnSchedule(),
                Options.Create(new EspnOptions { EspnS2 = "", Swid = "" }),
                NullLogger<EspnMatchupReader>.Instance
            ),
            sp.GetService<EspnDefenseRankReader>()
                ?? new EspnDefenseRankReader(
                    sp.GetRequiredService<IHttpClientFactory>(),
                    new EspnDefenseRankCache(factory.Clock),
                    sp.GetRequiredService<SleeperLeagueReader>(),
                    sp.GetRequiredService<EspnProTeamScheduleReader>()
                ),
            PlayoffReader(sp),
            NullLogger<EspnProvider>.Instance
        );
    }

    public sealed partial class FakeSleeperProvider
    {
        /// <summary>The ranks every league answers; none unless a test sets them.</summary>
        public Func<CancellationToken, Task<DefenseRanks>> DefenseRanks { get; set; } =
            _ => Task.FromResult(Application.Players.DefenseRanks.NotOffered);

        public Task<DefenseRanks> GetDefenseRanksAsync(
            string leagueId,
            CancellationToken ct = default
        ) => DefenseRanks(ct);
    }
}
