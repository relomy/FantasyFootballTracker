using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    public async Task A_team_carrying_my_token_is_owned_by_me()
    {
        var matcher = Matcher(("sleeper", "me"));

        Assert.True((await matcher.ForAsync("sleeper")).Owns(Team("r1", "u-alice", "me")));
    }

    [Fact]
    public async Task A_co_owned_team_is_owned_by_me()
    {
        // Sleeper emits every owner's and co-owner's tokens on the team.
        var matcher = Matcher(("sleeper", "u-me"));

        Assert.True(
            (await matcher.ForAsync("sleeper")).Owns(Team("r1", "u-alice", "alice", "u-me", "me"))
        );
    }

    [Fact]
    public async Task Token_comparison_ignores_case()
    {
        var matcher = Matcher(("espn", "{ABC-SWID}"));

        Assert.True((await matcher.ForAsync("espn")).Owns(Team("1", "{abc-swid}")));
    }

    [Fact]
    public async Task A_team_without_my_token_is_not_owned_by_me()
    {
        var matcher = Matcher(("sleeper", "me"));

        Assert.False((await matcher.ForAsync("sleeper")).Owns(Team("r2", "u-bob", "bob")));
    }

    [Fact]
    public async Task No_identity_for_the_provider_matches_no_team()
    {
        // Identity is per provider: a Sleeper identity never marks an ESPN team.
        var matcher = Matcher(("sleeper", "me"));

        Assert.False((await matcher.ForAsync("espn")).IsConfigured);
        Assert.False((await matcher.ForAsync("espn")).Owns(Team("1", "me")));
    }

    [Fact]
    public async Task A_roster_carries_owned_by_me_on_my_team_only()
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

        var marked = (await matcher.ForAsync("sleeper")).WithOwnedByMe(roster);

        Assert.Equal(new[] { false, true }, marked.Teams.Select(t => t.Team.OwnedByMe));
        // Everything else passes through untouched.
        Assert.Equal(3, marked.UnmappedRemainder);
        Assert.Equal("L1", marked.LeagueId);
        Assert.Equal("p1", marked.Teams[1].Players.Single().PlayerId);
        Assert.Equal(new[] { "me" }, marked.Teams[1].Team.OwnerIdentityTokens);
    }

    [Fact]
    public async Task A_roster_stays_neutral_without_an_identity()
    {
        var matcher = Matcher();
        var roster = new RosterDto(
            "L1",
            new List<TeamWithPlayersDto> { new(Team("r1", "me"), new List<PlayerDto>()) }
        );

        var marked = (await matcher.ForAsync("sleeper")).WithOwnedByMe(roster);

        Assert.False(marked.Teams.Single().Team.OwnedByMe);
    }

    [Fact]
    public async Task Judging_many_teams_consults_the_identity_seam_once()
    {
        var identity = new FakeIdentity(new Dictionary<string, string> { ["sleeper"] = "me" });
        var me = await new OwnedByMeMatcher(identity).ForAsync("sleeper");

        foreach (var id in new[] { "r1", "r2", "r3" })
            Assert.False(me.Owns(Team(id, "u-other")));

        Assert.Equal(1, identity.Calls);
    }

    private sealed class FakeIdentity(Dictionary<string, string> tokensByProvider) : IMyTeamIdentity
    {
        public int Calls { get; private set; }

        public Task<string?> GetIdentityTokenAsync(string provider, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(tokensByProvider.TryGetValue(provider, out var t) ? t : null);
        }
    }
}
