using FantasyFootball.Application.Ownership;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class OwnershipSummaryTests
{
    [Theory]
    // owned, total → availability
    [InlineData(0, 3, OwnershipAvailability.Available)] // owned in 0 configured leagues
    [InlineData(1, 3, OwnershipAvailability.AvailableInSome)] // owned in fewer than all
    [InlineData(2, 3, OwnershipAvailability.AvailableInSome)]
    [InlineData(3, 3, OwnershipAvailability.Owned)] // owned in all configured leagues
    [InlineData(0, 0, OwnershipAvailability.Unknown)] // no ownership data available
    public void Derive_maps_owned_and_total_to_availability(
        int owned,
        int total,
        OwnershipAvailability expected
    )
    {
        Assert.Equal(expected, OwnershipSummary.Derive(owned, total));
    }

    [Fact]
    public void From_no_checked_leagues_is_unknown_with_null_freshness()
    {
        var summary = OwnershipSummary.From(
            ownedLeagues: 0,
            checkedLeagues: 0,
            unavailableLeagues: 2,
            ownedIn: [],
            asOfUtc: null
        );

        Assert.Equal(OwnershipAvailability.Unknown, summary.Availability);
        Assert.Equal(0, summary.CheckedLeagues);
        Assert.Equal(2, summary.UnavailableLeagues);
        Assert.Null(summary.AsOfUtc);
    }

    [Fact]
    public void From_partial_data_derives_state_from_checked_leagues_only()
    {
        // 3 configured: 2 checked (owned in 1), 1 unavailable. Derive from the 2 we know.
        var asOf = new DateTimeOffset(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);
        var ownedIn = new[] { new OwnedLeagueRef("sleeper", "L1", "League One", "Team 9") };

        var summary = OwnershipSummary.From(
            ownedLeagues: 1,
            checkedLeagues: 2,
            unavailableLeagues: 1,
            ownedIn: ownedIn,
            asOfUtc: asOf
        );

        Assert.Equal(OwnershipAvailability.AvailableInSome, summary.Availability);
        Assert.Equal(1, summary.OwnedLeagues);
        Assert.Equal(2, summary.CheckedLeagues);
        Assert.Equal(1, summary.UnavailableLeagues);
        Assert.Equal(asOf, summary.AsOfUtc);
        Assert.Same(ownedIn, summary.OwnedIn);
    }
}
