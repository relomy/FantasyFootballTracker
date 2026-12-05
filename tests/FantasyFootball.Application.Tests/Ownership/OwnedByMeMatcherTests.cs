using System.Collections.Generic;
using System.Linq;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using Xunit;

namespace FantasyFootball.Application.Tests.Ownership;

// The single "is this team mine?" decision (docs/adr/0005, decision 2 as amended): the caller's
// identity for the team's provider must be one of the team's owner identity tokens.
public sealed class OwnedByMeMatcherTests
{
    private static TeamDto Team(string id, params string[] tokens) =>
        new(id, $"Team {id}", $"Owner {id}") { OwnerIdentityTokens = tokens };

    private static OwnedByMeMatcher Matcher(params (string provider, string token)[] identities) =>
        new(new FakeIdentity(identities.ToDictionary(i => i.provider, i => i.token)));

    [Fact]
    public void A_team_carrying_my_token_is_owned_by_me()
    {
        var matcher = Matcher(("sleeper", "me"));

        Assert.True(matcher.IsOwnedByMe("sleeper", Team("r1", "u-alice", "me")));
    }

    [Fact]
    public void A_co_owned_team_is_owned_by_me()
    {
        // Sleeper emits every owner's and co-owner's tokens on the team.
        var matcher = Matcher(("sleeper", "u-me"));

        Assert.True(matcher.IsOwnedByMe("sleeper", Team("r1", "u-alice", "alice", "u-me", "me")));
    }

    [Fact]
    public void Token_comparison_ignores_case()
    {
        var matcher = Matcher(("espn", "{ABC-SWID}"));

        Assert.True(matcher.IsOwnedByMe("espn", Team("1", "{abc-swid}")));
    }

    [Fact]
    public void A_team_without_my_token_is_not_owned_by_me()
    {
        var matcher = Matcher(("sleeper", "me"));

        Assert.False(matcher.IsOwnedByMe("sleeper", Team("r2", "u-bob", "bob")));
    }

    [Fact]
    public void No_identity_for_the_provider_matches_no_team()
    {
        // Identity is per provider: a Sleeper identity never marks an ESPN team.
        var matcher = Matcher(("sleeper", "me"));

        Assert.False(matcher.HasIdentity("espn"));
        Assert.False(matcher.IsOwnedByMe("espn", Team("1", "me")));
    }

    [Fact]
    public void A_roster_carries_owned_by_me_on_my_team_only()
    {
        var matcher = Matcher(("sleeper", "me"));
        var roster = new RosterDto(
            "L1",
            new List<TeamWithPlayersDto>
            {
                new(Team("r1", "u-bob"), new List<PlayerDto>()),
                new(Team("r2", "me"), new List<PlayerDto> { new("p1", "Player One", "RB", "SF") }),
            },
            UnmappedRemainder: 3
        );

        var marked = matcher.WithOwnedByMe("sleeper", roster);

        Assert.Equal(new[] { false, true }, marked.Teams.Select(t => t.Team.OwnedByMe));
        // Everything else passes through untouched.
        Assert.Equal(3, marked.UnmappedRemainder);
        Assert.Equal("L1", marked.LeagueId);
        Assert.Equal("p1", marked.Teams[1].Players.Single().PlayerId);
        Assert.Equal(new[] { "me" }, marked.Teams[1].Team.OwnerIdentityTokens);
    }

    [Fact]
    public void A_roster_stays_neutral_without_an_identity()
    {
        var matcher = Matcher();
        var roster = new RosterDto(
            "L1",
            new List<TeamWithPlayersDto> { new(Team("r1", "me"), new List<PlayerDto>()) }
        );

        var marked = matcher.WithOwnedByMe("sleeper", roster);

        Assert.False(marked.Teams.Single().Team.OwnedByMe);
    }

    private sealed class FakeIdentity(Dictionary<string, string> tokensByProvider) : IMyTeamIdentity
    {
        public string? GetIdentityToken(string provider) =>
            tokensByProvider.TryGetValue(provider, out var t) ? t : null;
    }
}
