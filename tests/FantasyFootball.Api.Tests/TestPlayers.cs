namespace FantasyFootball.Api.Tests;

/// <summary>
/// The API test host's player catalog, in Sleeper's payload shape and keyed by internal player id:
/// just enough players and fields for search, ownership and the ranking joins.
/// </summary>
internal static class TestPlayers
{
    public const string Json = """
        {
          "p1": { "full_name": "Player One", "position": "RB", "team": "SF",  "espn_id": "111", "sportradar_id": "00000000-0000-4000-8000-00000000000a", "injury_status": "Questionable", "age": 27, "years_exp": 5 },
          "p2": { "full_name": "Player Two", "position": "WR", "team": "MIN", "espn_id": "222", "sportradar_id": "" },
          "p4": { "full_name": "Player Four", "position": "RB", "team": "SF", "sportradar_id": "00000000-0000-4000-8000-00000000000d" },
          "k3": { "full_name": "Kicker Three", "position": "K", "team": "KC" },
          "HOU": { "first_name": "Houston", "last_name": "Texans", "position": "DEF", "team": "HOU" }
        }
        """;
}
