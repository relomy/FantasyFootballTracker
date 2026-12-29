using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.DependencyInjection;

namespace FantasyFootball.Api.Tests;

public sealed partial class ApiTestFactory
{
    private static EspnPlayoffReader PlayoffReader(IServiceProvider sp) =>
        new(sp.GetRequiredService<IHttpClientFactory>());

    public sealed partial class FakeSleeperProvider
    {
        /// <summary>The playoffs every league answers, unless it is in <see cref="FailingLeagues"/>.</summary>
        public PlayoffsDto Playoffs { get; set; } = new(null);

        public Task<PlayoffsDto> GetPlayoffsAsync(
            string leagueId,
            CancellationToken ct = default
        ) =>
            FailingLeagues.Contains(leagueId)
                ? throw new ProviderUnavailableException($"playoffs fetch failed for {leagueId}")
                : Task.FromResult(Playoffs);
    }
}
