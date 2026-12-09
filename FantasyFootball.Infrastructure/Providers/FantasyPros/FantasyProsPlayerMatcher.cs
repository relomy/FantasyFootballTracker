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
        // Names are matched in ranking order, each claiming its player for the entries after it.
        return [.. byIdOrDefense.Select(m => m.Player is null ? ClaimByName(m, claimed) : m)];
    }

    private MatchedRank ClaimByName(MatchedRank unmatched, HashSet<string?> claimed)
    {
        var player = ByName(unmatched.Ranked, claimed);
        claimed.Add(player?.PlayerId);
        return unmatched with { Player = player };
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
        var candidates = players
            .All.Where(p =>
                NflCodes.NormalizeTeam(p.NflTeam) == team
                && NflCodes.NormalizePositionClass(p.Position) == position
            )
            .ToArray();
        // An exact normalised name decides first, so a name that matched before still does; only
        // when none answers are suffixes (Jr., III...) ignored too.
        var name = names.Normalize(ranked.Name);
        var hits = Named(candidates, name, ignoreSuffix: false);
        if (hits.Length == 0)
            hits = Named(candidates, StripSuffix(name), ignoreSuffix: true);
        return
            hits is [var only]
            && !claimed.Contains(only.PlayerId)
            && players.TryGetDetail(only.PlayerId, out var player)
            ? player
            : null;
    }

    private PlayerLite[] Named(PlayerLite[] candidates, string name, bool ignoreSuffix) =>
        [
            .. candidates
                .Where(p =>
                    (
                        ignoreSuffix
                            ? StripSuffix(names.Normalize(p.FullName))
                            : names.Normalize(p.FullName)
                    ) == name
                )
                .Take(2),
        ];

    private static readonly HashSet<string> Suffixes = ["jr", "sr", "ii", "iii", "iv"];

    // A trailing generational suffix, in normalised (lower case, unpunctuated) text; a name that is
    // only a suffix keeps it.
    private static string StripSuffix(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 1 && Suffixes.Contains(words[^1])
            ? string.Join(' ', words[..^1])
            : name;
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
