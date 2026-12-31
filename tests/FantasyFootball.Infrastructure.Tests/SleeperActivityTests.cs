using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using FantasyFootball.Application.Dtos;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

public partial class SleeperProviderTests
{
    private const string ActivityUsers = """
        [
          { "user_id": "u1", "display_name": "Alice", "metadata": { "team_name": "Alpha" } },
          { "user_id": "u2", "display_name": "Bob", "metadata": { "team_name": "Bravo" } }
        ]
        """;

    private const string ActivityRosters = """
        [
          { "roster_id":1, "owner_id":"u1", "players": ["p-101"] },
          { "roster_id":2, "owner_id":"u2", "players": ["p-201"] }
        ]
        """;

    // The default state stub is week 5, so the feed reads legs 5 and 4.
    private static Dictionary<string, string> ActivityRoutes(
        string leg5 = "[]",
        string leg4 = "[]"
    ) =>
        new()
        {
            ["v1/league/demo-league/users"] = ActivityUsers,
            ["v1/league/demo-league/rosters"] = ActivityRosters,
            ["v1/league/demo-league/transactions/5"] = leg5,
            ["v1/league/demo-league/transactions/4"] = leg4,
        };

    private static async Task<IReadOnlyList<ActivityEntryDto>> ReadActivity(
        string leg5 = "[]",
        string leg4 = "[]",
        int weeks = 2
    )
    {
        var (sut, _, http) = BuildProviderWithStub(ActivityRoutes(leg5, leg4));
        using var ownedHttp = http;
        return await sut.GetActivityAsync("demo-league", weeks);
    }

    [Fact]
    public async Task GetActivityAsync_Maps_A_Waiver_Claim_With_Its_Bid_And_Drop()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"t1", "type":"waiver", "status":"complete", "leg":5,
                "created": 1700000000000, "status_updated": 1700000500000,
                "settings": { "waiver_bid": 17 },
                "adds": { "w-303": 1 }, "drops": { "p-101": 1 }, "roster_ids": [1] }
            ]
            """
        );

        var entry = Assert.Single(feed);
        Assert.Equal("t1", entry.Id);
        Assert.Equal("waiverClaim", entry.Type);
        Assert.Equal("complete", entry.Status);
        Assert.Equal(17m, entry.BidAmount);
        Assert.Equal(1700000500000, entry.At.ToUnixTimeMilliseconds());
        Assert.Collection(
            entry.Moves,
            add =>
            {
                Assert.Equal("add", add.Kind);
                Assert.Equal("Sam LaPorta", add.Player.FullName);
                Assert.Equal("r1", add.TeamId);
                Assert.Equal("Alpha", add.TeamName);
            },
            drop =>
            {
                Assert.Equal("drop", drop.Kind);
                Assert.Equal("Christian McCaffrey", drop.Player.FullName);
                Assert.Equal("r1", drop.TeamId);
            }
        );
    }

    [Fact]
    public async Task GetActivityAsync_Maps_A_Free_Agent_Add_And_A_Drop_Only_Move()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"fa", "type":"free_agent", "status":"complete", "leg":5,
                "created": 1700000100000, "status_updated": 1700000100000,
                "settings": null, "adds": { "w-303": 2 }, "drops": null, "roster_ids": [2] },
              { "transaction_id":"dr", "type":"free_agent", "status":"complete", "leg":5,
                "created": 1700000200000, "status_updated": 1700000200000,
                "adds": null, "drops": { "p-201": 2 }, "roster_ids": [2] }
            ]
            """
        );

        Assert.Equal(["dr", "fa"], feed.Select(e => e.Id));
        Assert.Equal(["drop", "freeAgentAdd"], feed.Select(e => e.Type));
        Assert.Null(feed[1].BidAmount);
        Assert.Equal("Bravo", feed[0].Moves.Single().TeamName);
    }

    [Fact]
    public async Task GetActivityAsync_Keeps_Pending_Apart_From_Complete()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"c", "type":"waiver", "status":"complete", "leg":5,
                "created": 1700000100000, "adds": { "w-303": 1 }, "roster_ids": [1] },
              { "transaction_id":"p", "type":"waiver", "status":"pending", "leg":5,
                "created": 1700000200000, "adds": { "p-102": 2 }, "roster_ids": [2] }
            ]
            """
        );

        Assert.Equal([("p", "pending"), ("c", "complete")], feed.Select(e => (e.Id, e.Status)));
    }

    [Fact]
    public async Task GetActivityAsync_Maps_A_Trade_With_Each_Side_And_Its_Picks()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"tr", "type":"trade", "status":"complete", "leg":5,
                "created": 1700000100000, "status_updated": 1700000300000,
                "roster_ids": [1, 2],
                "adds": { "p-201": 1, "p-101": 2 }, "drops": { "p-201": 2, "p-101": 1 },
                "draft_picks": [
                  { "season": "2027", "round": 2, "roster_id": 1, "previous_owner_id": 1, "owner_id": 2 }
                ] }
            ]
            """
        );

        var entry = Assert.Single(feed);
        Assert.Equal("trade", entry.Type);
        Assert.Equal(
            [("add", "p-201", "r1", "r2"), ("add", "p-101", "r2", "r1")],
            entry.Moves.Select(m => (m.Kind, m.Player.PlayerId, m.TeamId, m.FromTeamId))
        );
        Assert.Equal(["Alpha", "Bravo"], entry.Moves.Select(m => m.TeamName));
        var pick = Assert.Single(entry.Picks!);
        Assert.Equal(
            (2027, 2, "r1", "r2"),
            (pick.Season, pick.Round, pick.FromTeamId, pick.ToTeamId)
        );
    }

    [Fact]
    public async Task GetActivityAsync_Leaves_Out_Failed_And_Cancelled_Transactions()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"ok", "type":"waiver", "status":"complete", "leg":5,
                "created": 1700000100000, "adds": { "w-303": 1 }, "roster_ids": [1] },
              { "transaction_id":"f", "type":"waiver", "status":"failed", "leg":5,
                "created": 1700000200000, "adds": { "p-102": 2 }, "roster_ids": [2] },
              { "transaction_id":"c", "type":"trade", "status":"canceled", "leg":5,
                "created": 1700000300000, "adds": { "p-102": 2 }, "roster_ids": [2] },
              { "transaction_id":"c2", "type":"trade", "status":"cancelled", "leg":5,
                "created": 1700000400000, "adds": { "p-102": 2 }, "roster_ids": [2] }
            ]
            """
        );

        Assert.Equal("ok", Assert.Single(feed).Id);
    }

    [Fact]
    public async Task GetActivityAsync_Skips_Unmapped_Players_And_Transactions_Left_With_No_Moves()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"half", "type":"waiver", "status":"complete", "leg":5,
                "created": 1700000100000, "adds": { "w-303": 1 }, "drops": { "x-404": 1 },
                "roster_ids": [1] },
              { "transaction_id":"none", "type":"free_agent", "status":"complete", "leg":5,
                "created": 1700000200000, "adds": { "x-404": 2 }, "roster_ids": [2] }
            ]
            """
        );

        var entry = Assert.Single(feed);
        Assert.Equal("half", entry.Id);
        Assert.Equal("Sam LaPorta", Assert.Single(entry.Moves).Player.FullName);
    }

    [Fact]
    public async Task GetActivityAsync_Times_An_Entry_By_Created_When_Status_Updated_Is_Missing()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"a", "type":"free_agent", "status":"complete", "leg":5,
                "created": 1700000100000, "status_updated": null,
                "adds": { "w-303": 1 }, "roster_ids": [1] }
            ]
            """
        );

        Assert.Equal(1700000100000, Assert.Single(feed).At.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task GetActivityAsync_Leaves_Out_A_Transaction_With_No_Timestamp()
    {
        var feed = await ReadActivity(
            """
            [
              { "transaction_id":"a", "type":"free_agent", "status":"complete", "leg":5,
                "adds": { "w-303": 1 }, "roster_ids": [1] }
            ]
            """
        );

        Assert.Empty(feed);
    }

    [Fact]
    public async Task GetActivityAsync_Orders_Newest_First_Across_The_Current_And_Previous_Leg()
    {
        var feed = await ReadActivity(
            leg5: """
            [ { "transaction_id":"cur", "type":"free_agent", "status":"complete", "leg":5,
                "created": 1700000200000, "adds": { "w-303": 1 }, "roster_ids": [1] } ]
            """,
            leg4: """
            [ { "transaction_id":"prev", "type":"free_agent", "status":"complete", "leg":4,
                "created": 1700000100000, "adds": { "p-102": 2 }, "roster_ids": [2] } ]
            """
        );

        Assert.Equal(["cur", "prev"], feed.Select(e => e.Id));
    }

    [Fact]
    public async Task GetActivityAsync_Reads_Only_As_Many_Legs_As_Weeks_Asks_For()
    {
        var feed = await ReadActivity(
            leg4: """
            [ { "transaction_id":"prev", "type":"free_agent", "status":"complete", "leg":4,
                "created": 1700000100000, "adds": { "p-102": 2 }, "roster_ids": [2] } ]
            """,
            weeks: 1
        );

        Assert.Empty(feed);
    }

    [Fact]
    public async Task GetActivityAsync_Keeps_A_Trade_That_Moved_Only_Draft_Picks()
    {
        var feed = await ReadActivity(
            """
            [ { "transaction_id":"pk", "type":"trade", "status":"complete", "leg":5,
                "created": 1700000100000, "roster_ids": [1, 2], "adds": null, "drops": null,
                "draft_picks": [
                  { "season": "2027", "round": 1, "roster_id": 2, "previous_owner_id": 2, "owner_id": 1 }
                ] } ]
            """
        );

        var entry = Assert.Single(feed);
        Assert.Empty(entry.Moves);
        Assert.Single(entry.Picks!);
    }

    [Fact]
    public async Task GetActivityAsync_Leaves_Out_A_Trade_Whose_Players_Are_All_Unmapped_Even_With_Picks()
    {
        var feed = await ReadActivity(
            """
            [ { "transaction_id":"half", "type":"trade", "status":"complete", "leg":5,
                "created": 1700000100000, "roster_ids": [1, 2],
                "adds": { "x-404": 1 }, "drops": { "x-404": 2 },
                "draft_picks": [
                  { "season": "2027", "round": 1, "roster_id": 2, "previous_owner_id": 2, "owner_id": 1 }
                ] } ]
            """
        );

        Assert.Empty(feed);
    }

    [Fact]
    public async Task GetActivityAsync_Throws_When_A_Transactions_Read_Fails()
    {
        var routes = ActivityRoutes();
        var (sut, handler, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;
        handler.AddResponder("v1/league/demo-league/transactions/4", _ => new HttpResponseMessage(
            HttpStatusCode.InternalServerError
        ));

        await Assert.ThrowsAnyAsync<Exception>(() => sut.GetActivityAsync("demo-league", 2));
    }

    [Fact]
    public async Task GetActivityAsync_Maps_A_Commissioner_Move()
    {
        var feed = await ReadActivity(
            """
            [ { "transaction_id":"cm", "type":"commissioner", "status":"complete", "leg":5,
                "created": 1700000100000, "adds": { "w-303": 1 }, "roster_ids": [1] } ]
            """
        );

        Assert.Equal("commissioner", Assert.Single(feed).Type);
    }

    [Fact]
    public async Task GetActivityAsync_Names_A_Team_Without_A_Team_Name_After_Its_Owner()
    {
        var routes = ActivityRoutes(
            leg5: """
            [ { "transaction_id":"a", "type":"free_agent", "status":"complete", "leg":5,
                "created": 1700000100000, "adds": { "w-303": "1" } } ]
            """
        );
        routes["v1/league/demo-league/users"] =
            """[ { "user_id":"u1", "display_name":"Alice" } ]""";
        var (sut, _, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;

        var feed = await sut.GetActivityAsync("demo-league");

        var move = Assert.Single(Assert.Single(feed).Moves);
        Assert.Equal(("r1", "Team Alice"), (move.TeamId, move.TeamName));
    }

    [Fact]
    public async Task GetActivityAsync_Starts_From_The_States_Leg_Rather_Than_Its_Week()
    {
        var routes = ActivityRoutes(
            leg5: """
            [ { "transaction_id":"a", "type":"free_agent", "status":"complete", "leg":5,
                "created": 1700000100000, "adds": { "w-303": 1 } } ]
            """
        );
        routes["v1/state/nfl"] = """{ "season_type":"regular", "week": 4, "leg": 5 }""";
        var (sut, _, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;

        var feed = await sut.GetActivityAsync("demo-league");

        Assert.Equal("a", Assert.Single(feed).Id);
    }
}
