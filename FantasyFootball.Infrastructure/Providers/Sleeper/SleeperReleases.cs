namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>What a player's latest move in a league's recent transactions says about waivers.</summary>
internal enum SleeperReleaseKind
{
    /// <summary>No release on record, or a guillotine chop, which only the daily calendar governs.</summary>
    None,

    /// <summary>Released onto waivers at <see cref="SleeperRelease.At"/>.</summary>
    ToWaivers,

    /// <summary>Dropped within 24 h of the same team's free-agent add: straight to free agency.</summary>
    ToFreeAgency,

    /// <summary>The latest move is an add, yet the current rosters lack the player: the
    /// transactions lag the rosters, so the release is not on record yet.</summary>
    Unsettled,
}

internal readonly record struct SleeperRelease(SleeperReleaseKind Kind, DateTimeOffset At);

/// <summary>
/// Each player's latest release from a league's completed transactions. A drop that the same
/// transaction also adds (a trade) is no release, and a chop puts the player on the daily calendar
/// only (wiki issue172-pr3-sleeper-evidence).
/// </summary>
internal static class SleeperReleases
{
    private static readonly TimeSpan SameDay = TimeSpan.FromHours(24);

    public static IReadOnlyDictionary<string, SleeperRelease> Of(
        IEnumerable<SleeperTransaction> transactions
    )
    {
        var latest = new Dictionary<string, SleeperRelease>(StringComparer.Ordinal);
        var freeAgentAdds = new Dictionary<(string, int), DateTimeOffset>();
        foreach (var (t, at) in Completed(transactions))
        {
            var adds = t.adds ?? [];
            foreach (var (playerId, rosterId) in t.drops ?? [])
            {
                if (!adds.ContainsKey(playerId))
                    latest[playerId] = ReleaseOf(
                        t.type,
                        at,
                        freeAgentAdds.GetValueOrDefault((playerId, rosterId))
                    );
            }
            foreach (var (playerId, rosterId) in adds)
            {
                latest[playerId] = new SleeperRelease(SleeperReleaseKind.Unsettled, at);
                if (t.type == "free_agent")
                    freeAgentAdds[(playerId, rosterId)] = at;
            }
        }
        return latest;
    }

    private static SleeperRelease ReleaseOf(string type, DateTimeOffset at, DateTimeOffset addedAt)
    {
        if (type == "chopped")
            return new SleeperRelease(SleeperReleaseKind.None, at);
        return at - addedAt < SameDay
            ? new SleeperRelease(SleeperReleaseKind.ToFreeAgency, at)
            : new SleeperRelease(SleeperReleaseKind.ToWaivers, at);
    }

    // Completed moves, oldest first, timed by when they took effect.
    private static IEnumerable<(SleeperTransaction, DateTimeOffset)> Completed(
        IEnumerable<SleeperTransaction> transactions
    ) =>
        transactions
            .Select(t => (t, ms: t.status_updated ?? t.created))
            .Where(x => x.t.status == "complete" && x.ms is not null)
            .Select(x => (x.t, DateTimeOffset.FromUnixTimeMilliseconds(x.ms.GetValueOrDefault())))
            .OrderBy(x => x.Item2);
}
