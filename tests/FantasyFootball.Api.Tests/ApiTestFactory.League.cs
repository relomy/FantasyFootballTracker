using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;

namespace FantasyFootball.Api.Tests;

public sealed partial class ApiTestFactory
{
    public sealed partial class FakeSleeperProvider
    {
        /// <summary>Leagues whose league read throws, as a provider outage does.</summary>
        public HashSet<string> FailingLeagueReads { get; } = new(StringComparer.Ordinal);

        public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
        {
            if (FailingLeagueReads.Contains(leagueId))
                throw new ProviderUnavailableException($"league read failed for {leagueId}");

            return Task.FromResult<LeagueDto?>(
                new LeagueDto(
                    LeagueId: leagueId,
                    Name: "Test League",
                    Season: 2025,
                    Platform: "sleeper",
                    Sport: "nfl"
                )
            );
        }
    }
}
