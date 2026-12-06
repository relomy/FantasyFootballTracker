using FantasyFootball.Application.Ownership;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

public sealed class OwnershipSummaryTests
{
    [Theory]
    // owned, checked, unavailable → Ownership headline
    [InlineData(0, 3, 0, OwnershipHeadline.Unowned)] // owned in 0 configured leagues
    [InlineData(1, 3, 0, OwnershipHeadline.OwnedInSome)] // owned in fewer than all
    [InlineData(2, 3, 0, OwnershipHeadline.OwnedInSome)]
    [InlineData(3, 3, 0, OwnershipHeadline.Owned)] // owned in all, all verified
    [InlineData(2, 2, 1, OwnershipHeadline.OwnedInSome)] // owned in all checked, but 1 unverified
    [InlineData(0, 0, 2, OwnershipHeadline.Unknown)] // no ownership data available
    public void Derive_maps_counts_to_the_ownership_headline(
        int owned,
        int checkedLeagues,
        int unavailable,
        OwnershipHeadline expected
    )
    {
        Assert.Equal(
            expected,
            OwnershipSummary.Derive(owned, checkedLeagues, unavailable, noRosterSlotLeagues: 0)
        );
    }

    [Theory]
    [InlineData(2, 0, OwnershipHeadline.Unowned)] // every league answered No roster slot
    [InlineData(1, 1, OwnershipHeadline.Unowned)] // the rest Unknown: still a partial answer
    [InlineData(0, 2, OwnershipHeadline.Unknown)]
    public void No_roster_slot_leagues_answer_the_headline_without_joining_the_denominator(
        int noRosterSlot,
        int unavailable,
        OwnershipHeadline expected
    )
    {
        Assert.Equal(
            expected,
            OwnershipSummary.Derive(
                ownedLeagues: 0,
                checkedLeagues: 0,
                unavailableLeagues: unavailable,
                noRosterSlotLeagues: noRosterSlot
            )
        );
    }

    [Fact]
    public void Owned_requires_every_configured_league_verified()
    {
        // Owned in all checked leagues, but one league could not be checked -> not a full "Owned".
        Assert.Equal(
            OwnershipHeadline.OwnedInSome,
            OwnershipSummary.Derive(
                ownedLeagues: 2,
                checkedLeagues: 2,
                unavailableLeagues: 1,
                noRosterSlotLeagues: 0
            )
        );
        Assert.Equal(
            OwnershipHeadline.Owned,
            OwnershipSummary.Derive(
                ownedLeagues: 2,
                checkedLeagues: 2,
                unavailableLeagues: 0,
                noRosterSlotLeagues: 0
            )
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
            asOfUtc: null,
            noRosterSlotLeagues: 0
        );

        Assert.Equal(OwnershipHeadline.Unknown, summary.Headline);
        Assert.Equal(0, summary.CheckedLeagues);
        Assert.Equal(2, summary.UnavailableLeagues);
        Assert.Null(summary.AsOfUtc);
    }

    [Fact]
    public void From_partial_data_derives_state_from_checked_leagues_only()
    {
        // 3 configured: 2 checked (owned in 1, free in 1), 1 unavailable.
        var asOf = new DateTimeOffset(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);
        var ownedIn = new[] { new OwnedLeagueRef("sleeper", "L1", "League One", "Team 9", "t9") };
        var availableIn = new[] { AvailableLeagueRef.FreeAgent("sleeper", "L2", "League Two") };

        var summary = OwnershipSummary.From(
            ownedLeagues: 1,
            checkedLeagues: 2,
            unavailableLeagues: 1,
            ownedIn: ownedIn,
            availableIn: availableIn,
            asOfUtc: asOf,
            noRosterSlotLeagues: 0
        );

        Assert.Equal(OwnershipHeadline.OwnedInSome, summary.Headline);
        Assert.Equal(1, summary.OwnedLeagues);
        Assert.Equal(2, summary.CheckedLeagues);
        Assert.Equal(1, summary.UnavailableLeagues);
        Assert.Equal(asOf, summary.AsOfUtc);
        Assert.Same(ownedIn, summary.OwnedIn);
        Assert.Same(availableIn, summary.AvailableIn);
    }
}
