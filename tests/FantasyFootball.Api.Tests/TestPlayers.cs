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
          "p5": { "full_name": "Zoë O'Fallback", "position": "RB", "team": "JAX" },
          "p6": { "full_name": "Twin Namesake", "position": "RB", "team": "SF" },
          "p7": { "full_name": "Twin Namesake", "position": "RB", "team": "SF" },
          "p8": { "full_name": "Teamless Runner", "position": "RB" },
          "p9": { "full_name": "Milt Thirdman", "position": "RB", "team": "SF" },
          "p10": { "full_name": "Rex Suffixton Jr.", "position": "RB", "team": "SF" },
          "p11": { "full_name": "Dup Name", "position": "RB", "team": "SF" },
          "p12": { "full_name": "Dup Name Jr.", "position": "RB", "team": "SF" },
          "p13": { "full_name": "Iva Junior", "position": "RB", "team": "SF" },
          "p14": { "full_name": "Quinn Passer", "position": "QB", "team": "KC" },
          "p15": { "full_name": "Tad Tightend", "position": "TE", "team": "DET" },
          "k3": { "full_name": "Kicker Three", "position": "K", "team": "KC" },
          "HOU": { "first_name": "Houston", "last_name": "Texans", "position": "DEF", "team": "HOU" },
          "JAX": { "first_name": "Jacksonville", "last_name": "Jaguars", "position": "DEF", "team": "JAX" },
          "WAS": { "first_name": "Washington", "last_name": "Commanders", "position": "DEF", "team": "WAS" }
        }
        """;
}
