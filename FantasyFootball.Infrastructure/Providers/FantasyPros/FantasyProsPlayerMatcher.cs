using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Providers.FantasyPros;

/// <summary>Joins ranked FantasyPros players to canonical players (docs/adr/0006).</summary>
internal sealed class FantasyProsPlayerMatcher(
    SleeperPlayersCatalog catalog,
    PlayersSnapshot players,
    IPlayerSearchRanker names
)
{
    /// <summary>Each ranked player with their canonical player, in order; null when unmatched.</summary>
    public IReadOnlyList<(FantasyProsPlayer Ranked, PlayerDetail? Player)> Match(
        IReadOnlyList<FantasyProsPlayer> ranked
    )
    {
        var byIdOrDefense = ranked
            .Select(r => (Ranked: r, Player: BySportradarId(r) ?? ByDefenseTeam(r)))
            .ToArray();
        var claimed = byIdOrDefense
            .Select(m => m.Player?.PlayerId)
            .ToHashSet(StringComparer.Ordinal);
        return [.. byIdOrDefense.Select(m => (m.Ranked, m.Player ?? ByName(m.Ranked, claimed)))];
    }

    // The fallback: exactly one player with this normalised name, team and position. It is a guess,
    // so it is made afresh on every read, never kept or learned, and never takes a player an id
    // already claimed.
    private PlayerDetail? ByName(FantasyProsPlayer ranked, HashSet<string?> claimed)
    {
        var team = EspnCrosswalkDrift.NormalizeTeam(ranked.TeamId);
        if (team.Length == 0)
            return null;
        var position = EspnCrosswalkDrift.NormalizePositionClass(ranked.PositionId);
        var name = names.Normalize(ranked.Name);
        var hits = players
            .All.Where(p =>
                EspnCrosswalkDrift.NormalizeTeam(p.NflTeam) == team
                && EspnCrosswalkDrift.NormalizePositionClass(p.Position) == position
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
        EspnCrosswalkDrift.NormalizePositionClass(ranked.PositionId) == "DEF"
        && players.TryGetDetail(EspnCrosswalkDrift.NormalizeTeam(ranked.TeamId), out var defense)
            ? defense
            : null;

    private PlayerDetail? BySportradarId(FantasyProsPlayer ranked) =>
        catalog.TryMapSportradarToInternal(ranked.SportsdataId ?? "", out var id)
        && players.TryGetDetail(id, out var player)
            ? player
            : null;
}
