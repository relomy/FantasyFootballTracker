using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class LeagueRosterSnapshotsTests
{
    [Fact]
    public async Task Captures_configured_leagues_in_parallel_and_indexes_players()
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto>
            {
                ["L1"] = Roster("L1", "p1"),
                ["L2"] = Roster("L2", "p2"),
            },
            delay: TimeSpan.FromMilliseconds(25)
        );

        var snapshot = await provider.Snapshots("L1", "L2").CaptureAsync();

        Assert.Equal(2, provider.RosterCalls);
        Assert.Equal(2, snapshot.Leagues.Count);
        Assert.IsType<LeagueAvailability.Owned>(
            snapshot.Leagues.Single(l => l.LeagueId == "L1").AvailabilityOf("p1")
        );
        Assert.True(provider.MaximumConcurrentRosterCalls > 1);
    }

    [Fact]
    public async Task Skips_unknown_providers_and_falls_back_to_configured_league_id()
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto> { ["L1"] = Roster("L1") }
        );
        var options = new LeaguesOptions
        {
            ["missing"] = new() { "bad" },
            ["sleeper"] = new() { "L1" },
        };
        var snapshot = await provider.Snapshots(options).CaptureAsync();

        var league = Assert.Single(snapshot.Leagues);
        Assert.Equal("L1", league.LeagueName);
        Assert.Equal(1, provider.RosterCalls);
    }

    // League availability rule, in order (GLOSSARY "League availability"; docs/adr/0004).

    [Fact]
    public async Task Failed_roster_fetch_is_unknown_as_an_unavailable_league()
    {
        // A failed fetch throws, so it can never read as an empty, complete league.
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto>(),
            failing: new HashSet<string> { "down" }
        );
        var snapshot = await provider.Snapshots("down").CaptureAsync();

        Assert.Equal(
            new LeagueAvailability.Unknown(LeagueAvailability.UnknownReason.UnavailableLeague),
            Assert.Single(snapshot.Leagues).AvailabilityOf("p1")
        );
    }

    [Fact]
    public async Task Player_on_a_team_of_a_complete_roster_is_owned_by_that_team()
    {
        var league = await CaptureSingleAsync(Roster("L1", "p1"));

        var owned = Assert.IsType<LeagueAvailability.Owned>(league.AvailabilityOf("p1"));
        Assert.Equal("Team 1", owned.Team.Team.Name);
    }

    [Fact]
    public async Task Player_on_a_team_of_an_incomplete_roster_is_still_owned()
    {
        var league = await CaptureSingleAsync(Roster("L1", "p1") with { UnmappedRemainder = 2 });

        var owned = Assert.IsType<LeagueAvailability.Owned>(league.AvailabilityOf("p1"));
        Assert.Equal("Team 1", owned.Team.Team.Name);
    }

    [Fact]
    public async Task Player_absent_from_a_complete_roster_is_free()
    {
        var league = await CaptureSingleAsync(Roster("L1", "someone-else"));

        Assert.IsType<LeagueAvailability.Free>(league.AvailabilityOf("p1"));
    }

    [Fact]
    public async Task Player_in_a_loaded_league_with_no_teams_is_free()
    {
        // Pins the neighbour of an Unavailable league: a genuinely empty league is complete.
        var league = await CaptureSingleAsync(
            new RosterDto("L1", Array.Empty<TeamWithPlayersDto>())
        );

        Assert.IsType<LeagueAvailability.Free>(league.AvailabilityOf("p1"));
    }

    [Fact]
    public async Task Player_absent_from_an_incomplete_roster_is_unknown()
    {
        var league = await CaptureSingleAsync(
            Roster("L1", "someone-else") with
            {
                UnmappedRemainder = 2,
            }
        );

        Assert.Equal(
            new LeagueAvailability.Unknown(LeagueAvailability.UnknownReason.IncompleteRoster),
            league.AvailabilityOf("p1")
        );
    }

    private static async Task<LeagueRosterSnapshotLeague> CaptureSingleAsync(RosterDto roster)
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto> { [roster.LeagueId] = roster }
        );
        var snapshot = await provider.Snapshots(roster.LeagueId).CaptureAsync();
        return Assert.Single(snapshot.Leagues);
    }

    private static RosterDto Roster(string leagueId, string playerId = "p1") =>
        new(
            leagueId,
            new[]
            {
                new TeamWithPlayersDto(
                    new TeamDto("r1", "Team 1", "Owner"),
                    new[] { new PlayerDto(playerId, playerId, "RB", "SF") }
                ),
            }
        );
}
