namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>ESPN's numeric position and pro team ids, as the codes the rest of the app uses.</summary>
internal static class EspnPlayerCodes
{
    // Minimal mappings (extend as needed)
    private static readonly Dictionary<int, string> PositionsById = new()
    {
        [1] = "QB",
        [2] = "RB",
        [3] = "WR",
        [4] = "TE",
        [5] = "K",
        [16] = "DST", // Team defense
        [6] = "DL", // IDP
        [7] = "LB",
        [8] = "DB",
    };

    internal static string Position(int id) => PositionsById.GetValueOrDefault(id, "UNK");

    internal static IReadOnlyDictionary<int, string> ProTeamAbbrevsById { get; } =
        new Dictionary<int, string>
        {
            [1] = "ATL",
            [2] = "BUF",
            [3] = "CHI",
            [4] = "CIN",
            [5] = "CLE",
            [6] = "DAL",
            [7] = "DEN",
            [8] = "DET",
            [9] = "GB",
            [10] = "TEN", // (old HOU Oilers mapping in some old payloads)
            [11] = "IND",
            [12] = "KC",
            [13] = "LV", // Raiders
            [14] = "LAR",
            [15] = "MIA",
            [16] = "MIN",
            [17] = "NE",
            [18] = "NO",
            [19] = "NYG",
            [20] = "NYJ",
            [21] = "PHI",
            [22] = "ARI",
            [23] = "PIT",
            [24] = "LAC",
            [25] = "SF",
            [26] = "SEA",
            [27] = "TB",
            [28] = "WSH",
            [29] = "CAR",
            [30] = "JAX",
            [33] = "BAL",
            [34] = "HOU",
            [35] = "CLE", // sometimes used for CLE in certain feeds
        };

    internal static string ProTeam(int id) => ProTeamAbbrevsById.GetValueOrDefault(id, "FA");
}
