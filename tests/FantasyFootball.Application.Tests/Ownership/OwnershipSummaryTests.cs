using FantasyFootball.Application.Ownership;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class OwnershipSummaryTests
{
    [Theory]
    // owned, checked, unavailable → availability
    [InlineData(0, 3, 0, OwnershipAvailability.Available)] // owned in 0 configured leagues
    [InlineData(1, 3, 0, OwnershipAvailability.AvailableInSome)] // owned in fewer than all
    [InlineData(2, 3, 0, OwnershipAvailability.AvailableInSome)]
    [InlineData(3, 3, 0, OwnershipAvailability.Owned)] // owned in all, all verified
    [InlineData(2, 2, 1, OwnershipAvailability.AvailableInSome)] // owned in all checked, but 1 unverified
    [InlineData(0, 0, 2, OwnershipAvailability.Unknown)] // no ownership data available
    public void Derive_maps_counts_to_availability(
        int owned,
        int checkedLeagues,
        int unavailable,
        OwnershipAvailability expected
    )
    {
        Assert.Equal(expected, OwnershipSummary.Derive(owned, checkedLeagues, unavailable));
    }

    [Fact]
    public void Owned_requires_every_configured_league_verified()
    {
        // Owned in all checked leagues, but one league could not be checked -> not a full "Owned".
        Assert.Equal(
            OwnershipAvailability.AvailableInSome,
            OwnershipSummary.Derive(ownedLeagues: 2, checkedLeagues: 2, unavailableLeagues: 1)
        );
        Assert.Equal(
            OwnershipAvailability.Owned,
            OwnershipSummary.Derive(ownedLeagues: 2, checkedLeagues: 2, unavailableLeagues: 0)
        );
    }

    [Fact]
    public void From_no_checked_leagues_is_unknown_with_null_freshness()
    {
        var summary = OwnershipSummary.From(
            ownedLeagues: 0,
            checkedLeagues: 0,
            unavailableLeagues: 2,
            ownedIn: [],
            availableIn: [],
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
        // 3 configured: 2 checked (owned in 1, free in 1), 1 unavailable.
        var asOf = new DateTimeOffset(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);
        var ownedIn = new[] { new OwnedLeagueRef("sleeper", "L1", "League One", "Team 9") };
        var availableIn = new[] { new LeagueRef("sleeper", "L2", "League Two") };

        var summary = OwnershipSummary.From(
            ownedLeagues: 1,
            checkedLeagues: 2,
            unavailableLeagues: 1,
            ownedIn: ownedIn,
            availableIn: availableIn,
            asOfUtc: asOf
        );

        Assert.Equal(OwnershipAvailability.AvailableInSome, summary.Availability);
        Assert.Equal(1, summary.OwnedLeagues);
        Assert.Equal(2, summary.CheckedLeagues);
        Assert.Equal(1, summary.UnavailableLeagues);
        Assert.Equal(asOf, summary.AsOfUtc);
        Assert.Same(ownedIn, summary.OwnedIn);
        Assert.Same(availableIn, summary.AvailableIn);
    }
}
