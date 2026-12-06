using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using Xunit;
using static FantasyFootball.Application.Tests.Ownership.FakeRosterProvider;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class OwnershipSummaryAggregatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Maps_each_league_availability_to_counts_and_lists()
    {
        // One league per League availability; LeagueRosterSnapshotsTests pins which roster gives which.
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto>
            {
                ["owned"] = Roster("owned", "p1"),
                ["free"] = Roster("free", "someone-else"),
                ["incomplete"] = Roster("incomplete", "someone-else") with
                {
                    UnmappedRemainder = 1,
                },
            },
            failing: new HashSet<string> { "down" }
        );
        var snapshot = await provider
            .Snapshots("owned", "free", "incomplete", "down")
            .CaptureAsync(RunningBacks("p1"));

        var summary = OwnershipSummaryAggregator.Summarize(snapshot, new[] { "p1" }, Now)["p1"];

        Assert.Equal(1, summary.OwnedLeagues);
        Assert.Equal(2, summary.CheckedLeagues);
        Assert.Equal(2, summary.UnavailableLeagues);
        Assert.Equal(OwnershipHeadline.OwnedInSome, summary.Headline);
        Assert.Equal(Now, summary.AsOfUtc);
        Assert.Equal(
            new OwnedLeagueRef("sleeper", "owned", "owned", "Team 1", "r1"),
            Assert.Single(summary.OwnedIn)
        );
        Assert.Equal(
            AvailableLeagueRef.FreeAgent("sleeper", "free", "free"),
            Assert.Single(summary.AvailableIn)
        );
    }

    [Fact]
    public async Task Loaded_league_with_no_teams_is_free_agent_and_counted_as_checked()
    {
        var provider = new FakeRosterProvider(
            new Dictionary<string, RosterDto>
            {
                ["empty"] = new RosterDto("empty", Array.Empty<TeamWithPlayersDto>()),
            }
        );
        var snapshot = await provider.Snapshots("empty").CaptureAsync(RunningBacks("p1"));

        var summary = OwnershipSummaryAggregator.Summarize(snapshot, new[] { "p1" }, Now)["p1"];

        Assert.Equal(1, summary.CheckedLeagues);
        Assert.Equal(0, summary.OwnedLeagues);
        Assert.Equal(0, summary.UnavailableLeagues);
        Assert.Equal(OwnershipHeadline.Unowned, summary.Headline);
        Assert.Equal(
            AvailableLeagueRef.FreeAgent("sleeper", "empty", "empty"),
            Assert.Single(summary.AvailableIn)
        );
    }
}
