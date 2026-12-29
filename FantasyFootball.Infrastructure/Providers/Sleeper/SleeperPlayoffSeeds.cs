namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Sleeper's bracket names no seeds, so they are worked out: regular-season wins, then points for.
/// They count only when the bracket agrees with all of them.
/// </summary>
internal static class SleeperPlayoffSeeds
{
    private static readonly Dictionary<int, int> None = [];

    /// <summary>
    /// Seed by roster id: every bracket team, or none. The bracket's teams must be the best, those
    /// with a bye the best of those, and each first-round game best against worst.
    /// </summary>
    public static IReadOnlyDictionary<int, int> Of(
        IReadOnlyList<SleeperRoster> rosters,
        SleeperPlayoffTree tree
    )
    {
        var firstRound = tree.Rounds[0];
        var byes = Teams(firstRound.Where(g => g.IsBye));
        var teams = Teams(tree.Rounds.SelectMany(r => r));
        if (Ranked(rosters) is not { } ranked || ranked.Count < teams.Count)
            return None;

        var seeds = ranked
            .Take(teams.Count)
            .Select((id, i) => (id, seed: i + 1))
            .ToDictionary(x => x.id, x => x.seed);
        var pairSum = byes.Count + 1 + teams.Count;
        var agrees =
            teams.All(seeds.ContainsKey)
            && byes.All(id => seeds[id] <= byes.Count)
            && firstRound
                .Where(g => !g.IsBye)
                .All(g => g.Sides.Sum(s => s.RosterId is { } id ? seeds[id] : 0) == pairSum);
        return agrees ? seeds : None;
    }

    private static HashSet<int> Teams(IEnumerable<SleeperGame> games) =>
        games.SelectMany(g => g.Sides).Select(s => s.RosterId).OfType<int>().ToHashSet();

    // Best first; null when any record is missing, since that team's place is unknown.
    private static List<int>? Ranked(IReadOnlyList<SleeperRoster> rosters) =>
        rosters.All(r => r.settings is { wins: not null, fpts: not null })
            ? rosters
                .OrderByDescending(r => r.settings!.wins)
                .ThenByDescending(r => r.settings!.fpts)
                .ThenByDescending(r => r.settings!.fpts_decimal ?? 0)
                .Select(r => r.roster_id)
                .ToList()
            : null;
}
