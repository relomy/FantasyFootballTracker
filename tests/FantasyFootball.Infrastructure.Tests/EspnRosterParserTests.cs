using System.Text.Json;
using FantasyFootball.Infrastructure.Providers.Espn;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

// The roster parser on its own: a JSON string and a view in, rosters out.
public sealed class EspnRosterParserTests
{
    private static IReadOnlyList<EspnTeamRoster> Parse(string json, EspnLeagueView? view = null)
    {
        using var doc = JsonDocument.Parse(json);
        return EspnRosterParser.Parse(doc.RootElement, "123", view ?? EspnLeagueView.Empty);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "teams": null }""")]
    [InlineData("""{ "teams": {} }""")]
    [InlineData("[]")]
    public void Throws_When_The_Teams_Array_Is_Missing_Or_Malformed(string json) =>
        Assert.Throws<JsonException>(() => Parse(json));

    [Fact]
    public void Maps_Position_Pro_Team_And_Lineup_Slot_Per_Player()
    {
        var teams = Parse(
            """
            { "teams": [ { "id": 4, "roster": { "entries": [
              { "lineupSlotId": 0, "playerPoolEntry": { "player": { "id": 111, "fullName": "A QB", "defaultPositionId": 1, "proTeamId": 12 } } },
              { "playerPoolEntry": { "player": { "id": -16006, "fullName": "Cowboys", "defaultPositionId": 16, "proTeamId": 6 } } },
              { "playerPoolEntry": { "player": { "fullName": "No Id" } } },
              { "lineupSlotId": 20 }
            ] } } ] }
            """
        );

        var players = Assert.Single(teams).Players;
        Assert.Equal(
            [("111", "QB", "KC", (int?)0), ("-16006", "DST", "DAL", null)],
            players.Select(p => (p.EspnId, p.Position, p.ProTeam, p.LineupSlotId))
        );
    }

    [Fact]
    public void Names_The_Team_And_Owner_From_The_View()
    {
        var view = new EspnLeagueView(
            new Dictionary<int, EspnTeamInfo> { [1] = new("ONE", "Ann Lee", ["{A}", "{B}"]) },
            null
        );

        var teams = Parse("""{ "teams": [ { "id": 1 }, { "id": 2 } ] }""", view);

        Assert.Equal(
            [("1", "ONE", "Ann Lee"), ("2", "Team 2", "")],
            teams.Select(t => (t.TeamId, t.TeamName, t.Owner))
        );
        Assert.Equal(["{A}", "{B}"], teams[0].OwnerSwids);
    }

    [Fact]
    public void An_Id_To_Code_Table_Maps_Unknown_Ids_To_Placeholders()
    {
        Assert.Equal("UNK", EspnPlayerCodes.Position(99));
        Assert.Equal("FA", EspnPlayerCodes.ProTeam(0));
    }
}
