using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Tests;

// GetRostersAsync: the roster slot of each player.
public partial class SleeperProviderTests
{
    [Fact]
    public async Task GetRostersAsync_Sets_Slot_From_Starters_And_Reserve()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] =
                    """[ { "user_id":"u1", "display_name":"Alice" } ]""",
                ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1",
                    "players": ["p-101","p-102","p-103","p-104"],
                    "starters": ["p-101","0"], "reserve": ["p-103"], "taxi": ["p-104"] }
                ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Equal(
            [RosterSlot.Starter, RosterSlot.Bench, RosterSlot.Reserve, RosterSlot.Bench],
            roster.Teams[0].Players.Select(p => p.Slot)
        );
    }

    [Fact]
    public async Task GetRostersAsync_Leaves_Slot_Unknown_When_Payload_Has_No_Starters()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] =
                    """[ { "user_id":"u1", "display_name":"Alice" } ]""",
                ["v1/league/demo-league/rosters"] = """
                [ { "roster_id":1, "owner_id":"u1", "players": ["p-101"] } ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Equal(RosterSlot.Unknown, Assert.Single(roster.Teams[0].Players).Slot);
    }

    [Fact]
    public async Task GetRostersAsync_Keeps_Reserve_When_Payload_Has_No_Starters()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] =
                    """[ { "user_id":"u1", "display_name":"Alice" } ]""",
                ["v1/league/demo-league/rosters"] = """
                [ { "roster_id":1, "owner_id":"u1",
                    "players": ["p-101","p-103"], "reserve": ["p-103"] } ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Equal(
            [RosterSlot.Unknown, RosterSlot.Reserve],
            roster.Teams[0].Players.Select(p => p.Slot)
        );
    }

    [Fact]
    public async Task GetRostersAsync_Folds_Taxi_Into_Bench()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] =
                    """[ { "user_id":"u1", "display_name":"Alice" } ]""",
                ["v1/league/demo-league/rosters"] = """
                [ { "roster_id":1, "owner_id":"u1",
                    "players": ["p-104"], "starters": ["0"], "taxi": ["p-104"] } ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Equal(RosterSlot.Bench, Assert.Single(roster.Teams[0].Players).Slot);
    }
}
