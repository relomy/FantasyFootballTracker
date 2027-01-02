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

// A trending item's ownership as the real enrichment builds it: one entry per configured league, with
// its League availability and, when Owned, the owning team. The fake Sleeper provider rosters p1 in
// every league that loads; p2 (WR) and k3 (K) are on no team.
public sealed class TrendingOwnershipApiTests
{
    private static async Task<Dictionary<string, JsonElement>> OwnershipAsync(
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
                        sp.GetRequiredService<ILeagueRosterSnapshots>()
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
    public async Task An_owned_entry_carries_the_owning_team()
    {
        var p1 = (await OwnershipAsync())["p1"];

        Assert.Equal(
            """{"provider":"sleeper","leagueId":"L-fa","leagueName":"Test League","leagueAvailability":{"state":"owned"},"teamId":"r1","teamName":"Team 1"}""",
            p1[0].GetRawText()
        );
    }

    [Fact]
    public async Task Every_configured_league_sends_its_own_League_availability()
    {
        var p2 = (await OwnershipAsync())["p2"];

        Assert.Equal(
            """["""
                + """{"provider":"sleeper","leagueId":"L-fa","leagueName":"Test League","leagueAvailability":{"state":"freeAgent"}},"""
                + """{"provider":"sleeper","leagueId":"L-w","leagueName":"Test League","leagueAvailability":{"state":"onWaivers","waiverClearsAt":"2026-12-07T08:00:00+00:00"}},"""
                + """{"provider":"sleeper","leagueId":"L-down","leagueName":"L-down","leagueAvailability":{"state":"unknown","reason":"unavailableLeague"}}]""",
            p2.GetRawText()
        );
    }

    [Fact]
    public async Task No_roster_slot_stays_apart_from_an_Unknown_league()
    {
        var k3 = (await OwnershipAsync())["k3"];

        Assert.Equal(
            """["""
                + """{"provider":"sleeper","leagueId":"L-fa","leagueName":"Test League","leagueAvailability":{"state":"freeAgent"}},"""
                + """{"provider":"sleeper","leagueId":"L-w","leagueName":"Test League","leagueAvailability":{"state":"noRosterSlot"}},"""
                + """{"provider":"sleeper","leagueId":"L-down","leagueName":"L-down","leagueAvailability":{"state":"unknown","reason":"unavailableLeague"}}]""",
            k3.GetRawText()
        );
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
