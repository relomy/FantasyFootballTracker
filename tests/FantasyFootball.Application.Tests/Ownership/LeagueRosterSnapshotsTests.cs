using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using Xunit;
using static FantasyFootball.Application.Tests.Ownership.FakeRosterProvider;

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

        var snapshot = await provider.Snapshots("L1", "L2").CaptureAsync(RunningBacks("p1"));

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
        var snapshot = await provider.Snapshots(options).CaptureAsync(RunningBacks("p1"));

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
        var snapshot = await provider.Snapshots("down").CaptureAsync(RunningBacks("p1"));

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
    public async Task Player_absent_from_a_complete_roster_is_a_free_agent()
    {
        var league = await CaptureSingleAsync(Roster("L1", "someone-else"));

        Assert.IsType<LeagueAvailability.FreeAgent>(league.AvailabilityOf("p1"));
    }

    [Fact]
    public async Task Player_in_a_loaded_league_with_no_teams_is_a_free_agent()
    {
        // Pins the neighbour of an Unavailable league: a genuinely empty league is complete.
        var league = await CaptureSingleAsync(
            new RosterDto("L1", Array.Empty<TeamWithPlayersDto>())
        );

        Assert.IsType<LeagueAvailability.FreeAgent>(league.AvailabilityOf("p1"));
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

    [Fact]
    public async Task A_cancelled_waiver_status_lookup_propagates_instead_of_reading_unknown()
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto> { ["L1"] = Roster("L1", "someone-else") }
        );
        var snapshots = provider.Snapshots(
            new LeaguesOptions { ["sleeper"] = new() { "L1" } },
            new CancelledWaiverStatusLookup()
        );

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            snapshots.CaptureAsync(RunningBacks("p1"))
        );
    }

    [Fact]
    public async Task A_cancelled_lineup_read_propagates_instead_of_reading_unknown()
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto> { ["L1"] = Roster("L1", "someone-else") }
        )
        {
            LineupFailure = new OperationCanceledException(),
        };

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            provider.Snapshots("L1").CaptureAsync(RunningBacks("p1"))
        );
    }

    [Fact]
    public async Task A_failed_lineup_read_leaves_the_lineup_unknown_and_the_roster_usable()
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto> { ["L1"] = Roster("L1", "someone-else") }
        )
        {
            LineupFailure = new HttpRequestException("settings unavailable"),
        };

        var snapshot = await provider.Snapshots("L1").CaptureAsync(RunningBacks("p1"));

        Assert.IsType<LeagueAvailability.FreeAgent>(snapshot.Leagues[0].AvailabilityOf("p1"));
    }

    [Fact]
    public async Task A_lineup_without_the_players_position_is_no_roster_slot()
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto> { ["L1"] = Roster("L1", "someone-else") }
        );
        provider.Lineups["L1"] = new HashSet<string>(["QB", "WR"], StringComparer.Ordinal);

        var snapshot = await provider.Snapshots("L1").CaptureAsync(RunningBacks("p1"));

        Assert.IsType<LeagueAvailability.NoRosterSlot>(snapshot.Leagues[0].AvailabilityOf("p1"));
    }

    private sealed class CancelledWaiverStatusLookup : IWaiverStatusLookup
    {
        public Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
            string provider,
            string leagueId,
            IReadOnlyCollection<string> playerIds,
            CancellationToken ct = default
        ) => throw new OperationCanceledException();
    }

    private static async Task<LeagueRosterSnapshotLeague> CaptureSingleAsync(RosterDto roster)
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto> { [roster.LeagueId] = roster }
        );
        var snapshot = await provider.Snapshots(roster.LeagueId).CaptureAsync(RunningBacks("p1"));
        return Assert.Single(snapshot.Leagues);
    }
}
