using FantasyFootball.Infrastructure.Players;

namespace FantasyFootball.Infrastructure.Tests.Players;

// The D/ST ids recorded live (wiki issue172-pr2-espn-evidence): -(16000 + proTeamId) for ESPN's
// proTeam ids 1-30, 33 and 34, keyed by Sleeper's DEF team codes (WAS is ESPN's WSH).
public sealed class EspnDefenseIdsTests
{
    public static TheoryData<string, int> RecordedProTeamIds =>
        new()
        {
            { "ATL", 1 },
            { "BUF", 2 },
            { "CHI", 3 },
            { "CIN", 4 },
            { "CLE", 5 },
            { "DAL", 6 },
            { "DEN", 7 },
            { "DET", 8 },
            { "GB", 9 },
            { "TEN", 10 },
            { "IND", 11 },
            { "KC", 12 },
            { "LV", 13 },
            { "LAR", 14 },
            { "MIA", 15 },
            { "MIN", 16 },
            { "NE", 17 },
            { "NO", 18 },
            { "NYG", 19 },
            { "NYJ", 20 },
            { "PHI", 21 },
            { "ARI", 22 },
            { "PIT", 23 },
            { "LAC", 24 },
            { "SF", 25 },
            { "SEA", 26 },
            { "TB", 27 },
            { "WAS", 28 },
            { "CAR", 29 },
            { "JAX", 30 },
            { "BAL", 33 },
            { "HOU", 34 },
        };

    [Theory]
    [MemberData(nameof(RecordedProTeamIds))]
    public void Every_sleeper_defense_maps_to_its_recorded_espn_dst_id(string team, int proTeamId)
    {
        Assert.Equal($"-{16000 + proTeamId}", EspnDefenseIds.ForTeam(team));
    }

    [Theory]
    [InlineData("WSH")] // ESPN's code; Sleeper never sends it
    [InlineData("FA")]
    [InlineData("XYZ")]
    [InlineData(null)]
    public void A_code_that_is_not_a_sleeper_team_has_no_dst_id(string? team)
    {
        Assert.Null(EspnDefenseIds.ForTeam(team));
    }
}
