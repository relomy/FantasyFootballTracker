using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Players;

internal sealed record SleeperPlayersCatalogBuildResult(
    PlayersSnapshot Snapshot,
    SleeperPlayersIndex Index,
    Dictionary<string, string> EspnMap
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

        foreach (var (id, p) in raw)
        {
            var full = !string.IsNullOrWhiteSpace(p.full_name)
                ? p.full_name!
                : $"{p.first_name} {p.last_name}".Trim();

            details[id] = new PlayerDetail(
                PlayerId: id,
                FullName: string.IsNullOrWhiteSpace(full) ? id : full,
                Position: p.position ?? "UNK",
                NflTeam: p.team ?? "FA",
                // SearchRank stays null here (as before); the index below ranks separately.
                SearchRank: null,
                InjuryStatus: p.injury_status,
                ByeWeek: null, // not in the bulk payload; see #36
                Age: p.age,
                YearsExperience: p.years_exp
            );

            if (!string.IsNullOrEmpty(p.espn_id))
            {
                espnMap[p.espn_id] = id;
            }

            // normalized forms for prefix index
            var fullNorm = ranker.Normalize(full ?? string.Empty);
            var last = ranker.ExtractLastName(full ?? string.Empty);
            var lastNorm = ranker.Normalize(last ?? string.Empty);

            // lower search_rank value means more popular; normalize null/0 → large number
            var sr = (p.search_rank is > 0) ? p.search_rank!.Value : int.MaxValue / 2;

            rows.Add(
                new SleeperPlayersIndex.Row(
                    SearchRank: sr,
                    PlayerId: id,
                    FullNameNorm: fullNorm,
                    LastNameNorm: lastNorm,
                    Position: p.position ?? "UNK",
                    Team: p.team ?? "FA"
                )
            );
        }

        var snapshot = new PlayersSnapshot(details);
        var index = new SleeperPlayersIndex(rows, logger);

        return new SleeperPlayersCatalogBuildResult(snapshot, index, espnMap);
    }
}
