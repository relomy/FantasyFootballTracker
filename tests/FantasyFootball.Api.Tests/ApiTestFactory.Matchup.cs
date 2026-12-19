using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;

namespace FantasyFootball.Api.Tests;

public sealed partial class ApiTestFactory
{
    public sealed partial class FakeSleeperProvider
    {
        /// <summary>The pairing every league answers, unless it is in <see cref="FailingLeagues"/>.</summary>
        public MatchupDto Matchup { get; set; } = MatchupDto.None();

        public string? LastMatchupTeamRequested { get; private set; }

        public Task<MatchupDto> GetMatchupAsync(
            string leagueId,
            string teamId,
            CancellationToken ct = default
        )
        {
            LastMatchupTeamRequested = teamId;
            if (FailingLeagues.Contains(leagueId))
                throw new ProviderUnavailableException($"matchup fetch failed for {leagueId}");

            return Task.FromResult(Matchup);
        }
    }
}
