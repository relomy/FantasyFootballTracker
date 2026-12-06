using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Trending;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FantasyFootball.Api.Tests;

// The trending ownership summary as the real enrichment builds it: the Ownership headline, and
// "Available in" entries carrying each league's Free agent or On waivers answer. The fake Sleeper
// provider rosters p1 in every league that loads; p2 (WR) and k3 (K) are on no team.
public sealed class TrendingOwnershipSummaryApiTests
{
    private static async Task<Dictionary<string, JsonElement>> SummariesAsync(
        Action<ApiTestFactory.FakeSleeperProvider>? arrange = null
    )
    {
        await using var baseFactory = new ApiTestFactory();
        baseFactory.SleeperProvider.FailingLeagues.Add("L-down");
        baseFactory.SleeperProvider.LineupPositions["L-fa"] = Positions("QB", "WR", "K");
        baseFactory.SleeperProvider.LineupPositions["L-w"] = Positions("QB", "WR");
        arrange?.Invoke(baseFactory.SleeperProvider);
        var lookup = new FakeWaiverStatusLookup
        {
            ByLeague =
            {
                ["L-fa"] = new()
                {
                    ["p2"] = new WaiverStatus.FreeAgent(),
                    ["k3"] = new WaiverStatus.FreeAgent(),
                },
                ["L-w"] = new()
                {
                    ["p2"] = new WaiverStatus.OnWaivers(
                        new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero)
                    ),
                },
            },
        };
        await using var factory = baseFactory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Leagues:sleeper:0"] = "L-fa",
                            ["Leagues:sleeper:1"] = "L-w",
                            ["Leagues:sleeper:2"] = "L-down",
                        }
                    )
            );
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<IWaiverStatusLookup>();
                s.AddSingleton<IWaiverStatusLookup>(lookup);
                s.RemoveAll<ITrendingSignalSource>();
                s.AddSingleton<ITrendingSignalSource>(new FixedAdds("p1", "p2", "k3"));
                s.RemoveAll<ITrendingPlayersService>();
                s.AddSingleton<ITrendingPlayersService>(
                    sp => new OwnershipEnrichingTrendingPlayersService(
                        sp.GetRequiredService<TrendingPlayersService>(),
                        sp.GetRequiredService<ILeagueRosterSnapshots>(),
                        sp.GetRequiredService<ITrendingClock>()
                    )
                );
            });
        });

        var trending = await factory
            .CreateClient()
            .GetFromJsonAsync<JsonElement>("/api/trending/players");
        return trending
            .GetProperty("adds")
            .GetProperty("items")
            .EnumerateArray()
            .ToDictionary(
                i => i.GetProperty("player").GetProperty("playerId").GetString()!,
                i => i.GetProperty("ownership").Clone()
            );
    }

    [Fact]
    public async Task The_headline_says_whether_the_player_is_rostered_never_whether_addable()
    {
        var summaries = await SummariesAsync();

        Assert.Equal("ownedInSome", summaries["p1"].GetProperty("headline").GetString());
        Assert.Equal("unowned", summaries["p2"].GetProperty("headline").GetString());
        Assert.False(summaries["p1"].TryGetProperty("availability", out _));
    }

    [Fact]
    public async Task Owned_in_carries_the_owning_teams_id_for_the_web_to_match_viewing_as()
    {
        var p1 = (await SummariesAsync())["p1"];

        var owned = p1.GetProperty("ownedIn").EnumerateArray().ToArray();
        Assert.NotEmpty(owned);
        Assert.All(owned, o => Assert.Equal("r1", o.GetProperty("teamId").GetString()));
    }

    [Fact]
    public async Task Available_in_lists_free_agent_and_waiver_leagues_with_the_clear_time()
    {
        var p2 = (await SummariesAsync())["p2"];

        Assert.Equal(
            """[{"provider":"sleeper","leagueId":"L-fa","leagueName":"Test League","state":"freeAgent"},"""
                + """{"provider":"sleeper","leagueId":"L-w","leagueName":"Test League","state":"onWaivers","waiverClearsAt":"2026-12-07T08:00:00+00:00"}]""",
            p2.GetProperty("availableIn").GetRawText()
        );
        Assert.Equal(2, p2.GetProperty("checkedLeagues").GetInt32());
        Assert.Equal(1, p2.GetProperty("unavailableLeagues").GetInt32());
    }

    [Fact]
    public async Task A_league_with_no_roster_slot_leaves_the_headline_count_and_available_in()
    {
        var k3 = (await SummariesAsync())["k3"];

        Assert.Equal(1, k3.GetProperty("checkedLeagues").GetInt32());
        Assert.Equal(1, k3.GetProperty("unavailableLeagues").GetInt32());
        Assert.Equal(
            "L-fa",
            Assert
                .Single(k3.GetProperty("availableIn").EnumerateArray())
                .GetProperty("leagueId")
                .GetString()
        );
    }

    [Fact]
    public async Task A_player_no_answered_league_has_a_slot_for_is_unowned_not_unknown()
    {
        // L-w and now L-fa start no kicker; L-down is unavailable.
        var k3 = (
            await SummariesAsync(sleeper => sleeper.LineupPositions["L-fa"] = Positions("QB", "WR"))
        )["k3"];

        Assert.Equal("unowned", k3.GetProperty("headline").GetString());
        Assert.Equal(0, k3.GetProperty("checkedLeagues").GetInt32());
        Assert.Equal(1, k3.GetProperty("unavailableLeagues").GetInt32());
        Assert.Empty(k3.GetProperty("availableIn").EnumerateArray());
        Assert.NotEqual(JsonValueKind.Null, k3.GetProperty("asOfUtc").ValueKind);
    }

    private static HashSet<string> Positions(params string[] positions) =>
        new(positions, StringComparer.Ordinal);

    private sealed class FixedAdds(params string[] ids) : ITrendingSignalSource
    {
        public Task<IReadOnlyList<TrendingSignalEntry>> GetAsync(
            string activityType,
            int lookbackHours,
            int limit,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlyList<TrendingSignalEntry>>(
                activityType == "add"
                    ? ids.Select(id => new TrendingSignalEntry(id, 5)).ToList()
                    : []
            );
    }
}
