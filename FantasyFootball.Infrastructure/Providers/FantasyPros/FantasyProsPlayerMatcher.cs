using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;

namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>A ranked player with their canonical player; null when unmatched.</summary>
internal sealed record MatchedRank(FantasyProsPlayer Ranked, PlayerDetail? Player);

/// <summary>Joins ranked FantasyPros players to canonical players (docs/adr/0006).</summary>
internal sealed class FantasyProsPlayerMatcher(
    SleeperPlayersCatalog catalog,
    PlayersSnapshot players,
    IPlayerSearchRanker names
)
{
    /// <summary>Each ranked player matched, in order.</summary>
    public IReadOnlyList<MatchedRank> Match(IReadOnlyList<FantasyProsPlayer> ranked)
    {
        var byIdOrDefense = ranked
            .Select(r => new MatchedRank(r, BySportradarId(r) ?? ByDefenseTeam(r)))
            .ToArray();
        var claimed = byIdOrDefense
            .Select(m => m.Player?.PlayerId)
            .ToHashSet(StringComparer.Ordinal);
        return
        [
            .. byIdOrDefense.Select(m => m with { Player = m.Player ?? ByName(m.Ranked, claimed) }),
        ];
    }

    // The fallback: exactly one player with this normalised name, team and position. It is a guess,
    // so it is made afresh on every read, never kept or learned, and never takes a player an id
    // already claimed.
    private PlayerDetail? ByName(FantasyProsPlayer ranked, HashSet<string?> claimed)
    {
        var team = NflCodes.NormalizeTeam(ranked.TeamId);
        if (team.Length == 0)
            return null;
        var position = NflCodes.NormalizePositionClass(ranked.PositionId);
        var name = names.Normalize(ranked.Name);
        var hits = players
            .All.Where(p =>
                NflCodes.NormalizeTeam(p.NflTeam) == team
                && NflCodes.NormalizePositionClass(p.Position) == position
                && names.Normalize(p.FullName) == name
            )
            .Take(2)
            .ToArray();
        return
            hits is [var only]
            && !claimed.Contains(only.PlayerId)
            && players.TryGetDetail(only.PlayerId, out var player)
            ? player
            : null;
    }

    // Sleeper's team defense has no Sportradar id: its player id is the team code.
    private PlayerDetail? ByDefenseTeam(FantasyProsPlayer ranked) =>
        NflCodes.NormalizePositionClass(ranked.PositionId) == "DEF"
        && players.TryGetDetail(NflCodes.NormalizeTeam(ranked.TeamId), out var defense)
            ? defense
            : null;

    private PlayerDetail? BySportradarId(FantasyProsPlayer ranked) =>
        catalog.TryMapSportradarToInternal(ranked.SportsdataId ?? "", out var id)
        && players.TryGetDetail(id, out var player)
            ? player
            : null;
}
