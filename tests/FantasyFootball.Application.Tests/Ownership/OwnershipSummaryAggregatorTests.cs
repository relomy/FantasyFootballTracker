using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class OwnershipSummaryAggregatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Aggregates_owned_available_and_incomplete_leagues()
    {
        var snapshot = new LeagueRosterSnapshot(
            new[]
            {
                League("L1", Team("r1", "Team 1", "p1")),
                League("L2"),
                League("L3", dataComplete: false),
            }
        );

        var summary = OwnershipSummaryAggregator.Summarize(snapshot, new[] { "p1" }, Now)["p1"];

        Assert.Equal(OwnershipAvailability.AvailableInSome, summary.Availability);
        Assert.Equal(1, summary.OwnedLeagues);
        Assert.Equal(2, summary.CheckedLeagues);
        Assert.Equal(1, summary.UnavailableLeagues);
        Assert.Equal(Now, summary.AsOfUtc);
        Assert.Equal("L1", Assert.Single(summary.OwnedIn).LeagueId);
        Assert.Equal("L2", Assert.Single(summary.AvailableIn).LeagueId);
    }

    [Fact]
    public void Unavailable_snapshot_leagues_are_not_checked()
    {
        var snapshot = new LeagueRosterSnapshot(
            new[] { League("L1", dataAvailable: false), League("L2") }
        );

        var summary = OwnershipSummaryAggregator.Summarize(snapshot, new[] { "p1" }, Now)["p1"];

        Assert.Equal(OwnershipAvailability.Available, summary.Availability);
        Assert.Equal(1, summary.CheckedLeagues);
        Assert.Equal(1, summary.UnavailableLeagues);
    }

    private static LeagueRosterSnapshotLeague League(
        string id,
        TeamWithPlayersDto? team = null,
        bool dataComplete = true,
        bool dataAvailable = true
    )
    {
        var teams = team is null ? Array.Empty<TeamWithPlayersDto>() : new[] { team };
        var owners = teams
            .SelectMany(t => t.Players.Select(p => (p.PlayerId, Team: t)))
            .ToDictionary(x => x.PlayerId, x => x.Team, StringComparer.Ordinal);
        return new("sleeper", id, "League " + id, teams, owners, dataComplete, dataAvailable);
    }

    private static TeamWithPlayersDto Team(string id, string name, string playerId) =>
        new(
            new TeamDto(id, name, "Owner"),
            new[] { new PlayerDto(playerId, playerId, "RB", "SF") }
        );
}
