using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

internal sealed record SleeperPlayersCatalogBuildResult(
    PlayersSnapshot Snapshot,
    SleeperPlayersIndex Index,
    Dictionary<string, string> EspnMap,
    Dictionary<string, string> SportradarMap
);

internal static class SleeperPlayersSnapshotBuilder
{
    internal static SleeperPlayersCatalogBuildResult Build(
        Dictionary<string, SleeperPlayer> raw,
        IPlayerSearchRanker ranker,
        ILogger logger
    )
    {
        // map for PlayersSnapshot (id -> PlayerDetail); search projects down to PlayerLite
        var details = new Dictionary<string, PlayerDetail>(raw.Count, StringComparer.Ordinal);
        // rank/index rows builder
        var rows = new List<SleeperPlayersIndex.Row>(raw.Count);
        // espn crosswalk
        var espnMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var sportradarMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (id, p) in raw)
        {
            AddPlayer(id, p, ranker, details, rows, espnMap);
            AddSportradarMapping(id, p, sportradarMap);
        }

        var snapshot = new PlayersSnapshot(details);
        var index = new SleeperPlayersIndex(rows, logger);

        return new SleeperPlayersCatalogBuildResult(snapshot, index, espnMap, sportradarMap);
    }

    // Sportradar id -> internal id. A DEF row has none. The first in the payload keeps a shared id.
    private static void AddSportradarMapping(
        string id,
        SleeperPlayer player,
        Dictionary<string, string> sportradarMap
    )
    {
        if (!string.IsNullOrEmpty(player.sportradar_id))
        {
            sportradarMap.TryAdd(player.sportradar_id, id);
        }
    }

    private static void AddPlayer(
        string id,
        SleeperPlayer player,
        IPlayerSearchRanker ranker,
        Dictionary<string, PlayerDetail> details,
        List<SleeperPlayersIndex.Row> rows,
        Dictionary<string, string> espnMap
    )
    {
        var full = !string.IsNullOrWhiteSpace(player.full_name)
            ? player.full_name
            : $"{player.first_name} {player.last_name}".Trim();
        var fullName = string.IsNullOrWhiteSpace(full) ? id : full;

        details[id] = CreateDetail(id, player, fullName);
        AddEspnMapping(id, player, espnMap);
        AddIndexRow(id, player, full, ranker, rows);
    }

    private static PlayerDetail CreateDetail(string id, SleeperPlayer player, string fullName) =>
        new(
            PlayerId: id,
            FullName: fullName,
            Position: player.position ?? "UNK",
            NflTeam: player.team ?? "FA",
            // SearchRank stays null here (as before); the index below ranks separately.
            SearchRank: null,
            InjuryStatus: InjuryVocabulary.Normalize(player.injury_status),
            ByeWeek: null, // not in the bulk payload; the detail endpoint adds it from ESPN's schedule
            Age: player.age,
            YearsExperience: player.years_exp
        );

    // ESPN id -> internal id. A DEF row has no espn_id, so its ESPN D/ST id comes from its team.
    // When two rows share an ESPN id, the first in the payload keeps it, in both directions.
    private static void AddEspnMapping(
        string id,
        SleeperPlayer player,
        Dictionary<string, string> espnMap
    )
    {
        if (EspnIdOf(id, player) is { } espnId)
        {
            espnMap.TryAdd(espnId, id);
        }
    }

    private static string? EspnIdOf(string id, SleeperPlayer player)
    {
        if (!string.IsNullOrEmpty(player.espn_id))
            return player.espn_id;
        return string.Equals(player.position, "DEF", StringComparison.OrdinalIgnoreCase)
            ? EspnDefenseIds.ForTeam(player.team ?? id)
            : null;
    }

    private static void AddIndexRow(
        string id,
        SleeperPlayer player,
        string full,
        IPlayerSearchRanker ranker,
        List<SleeperPlayersIndex.Row> rows
    )
    {
        var fullNorm = ranker.Normalize(full ?? string.Empty);
        var last = ranker.ExtractLastName(full ?? string.Empty);
        var lastNorm = ranker.Normalize(last ?? string.Empty);
        var rank = player.search_rank is > 0 ? player.search_rank.Value : int.MaxValue / 2;

        rows.Add(
            new SleeperPlayersIndex.Row(
                SearchRank: rank,
                PlayerId: id,
                FullNameNorm: fullNorm,
                LastNameNorm: lastNorm,
                Position: player.position ?? "UNK",
                Team: player.team ?? "FA"
            )
        );
    }
}
