namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// ESPN's D/ST player id for a Sleeper DEF row, whose payload carries no <c>espn_id</c>. Recorded
/// live (wiki issue172-pr2-espn-evidence): every ESPN D/ST id is <c>-(16000 + proTeamId)</c>, and
/// ESPN's <c>proTeamSchedules_wl</c> view gives each proTeamId's abbreviation. Sleeper's codes
/// match ESPN's except WAS (ESPN WSH). A team code not listed has no D/ST id.
/// </summary>
internal static class EspnDefenseIds
{
    private static readonly Dictionary<string, int> ProTeamIdBySleeperCode = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["ATL"] = 1,
        ["BUF"] = 2,
        ["CHI"] = 3,
        ["CIN"] = 4,
        ["CLE"] = 5,
        ["DAL"] = 6,
        ["DEN"] = 7,
        ["DET"] = 8,
        ["GB"] = 9,
        ["TEN"] = 10,
        ["IND"] = 11,
        ["KC"] = 12,
        ["LV"] = 13,
        ["LAR"] = 14,
        ["MIA"] = 15,
        ["MIN"] = 16,
        ["NE"] = 17,
        ["NO"] = 18,
        ["NYG"] = 19,
        ["NYJ"] = 20,
        ["PHI"] = 21,
        ["ARI"] = 22,
        ["PIT"] = 23,
        ["LAC"] = 24,
        ["SF"] = 25,
        ["SEA"] = 26,
        ["TB"] = 27,
        ["WAS"] = 28,
        ["CAR"] = 29,
        ["JAX"] = 30,
        ["BAL"] = 33,
        ["HOU"] = 34,
    };

    public static string? ForTeam(string? sleeperTeamCode) =>
        sleeperTeamCode is not null
        && ProTeamIdBySleeperCode.TryGetValue(sleeperTeamCode, out var proTeamId)
            ? (-(16000 + proTeamId)).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : null;
}
