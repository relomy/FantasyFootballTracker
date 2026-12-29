using FantasyFootball.Application.Errors;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>Reads a Sleeper matchups payload: who a roster plays, and with whom it starts.</summary>
internal static class SleeperMatchups
{
    // "0" in starters is Sleeper's empty-slot sentinel, never a player.
    private const string EmptySlot = "0";

    /// <summary>A week's entries. A missing payload is unreadable, not a week without any.</summary>
    public static async Task<List<SleeperMatchupEntry>> ReadAsync(
        SleeperApiClient api,
        string leagueId,
        int week,
        CancellationToken ct
    ) =>
        await api.GetMatchupsAsync(leagueId, week, ct)
        ?? throw new ProviderUnavailableException(
            $"Sleeper matchups for league {leagueId} could not be loaded."
        );

    /// <summary>
    /// The entry paired with <paramref name="rosterId"/>: the one other entry sharing its
    /// matchup_id. Null when the roster is absent, has no matchup_id yet, or is not paired with
    /// exactly one other roster.
    /// </summary>
    public static SleeperMatchupEntry? OpponentOf(
        IEnumerable<SleeperMatchupEntry> entries,
        int rosterId
    )
    {
        var all = entries.ToList();
        if (all.FirstOrDefault(e => e.roster_id == rosterId)?.matchup_id is not { } id)
            return null;

        var others = all.Where(e => e.matchup_id == id && e.roster_id != rosterId).ToList();
        return others.Count == 1 ? others[0] : null;
    }

    public static IReadOnlyList<string> StarterIds(SleeperMatchupEntry entry) =>
        (entry.starters ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id) && id != EmptySlot)
            .ToList();
}
