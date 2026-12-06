using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Builds a Recent activity entry (GLOSSARY "Activity entry") from one Sleeper transaction.
/// </summary>
internal static class SleeperActivityEntries
{
    /// <summary>
    /// The entry for <paramref name="t"/>, or null when it is left out: failed or cancelled, of a
    /// type the feed does not show, without a timestamp, or with no player moves left. A player
    /// missing from the catalog snapshot is skipped. A trade keeps its picks only when it moved no
    /// players at all; a trade whose players were all skipped is left out whole.
    /// </summary>
    public static ActivityEntryDto? From(
        SleeperTransaction t,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    )
    {
        if (
            SleeperTransactionRules.IsLeftOut(t.status)
            || (t.status_updated ?? t.created) is not long at
        )
            return null;

        var adds = t.adds ?? [];
        return TypeOf(t.type, adds.Count > 0) is string type
            ? Build(t, at, type, teamNames, snapshot)
            : null;
    }

    private static ActivityEntryDto? Build(
        SleeperTransaction t,
        long at,
        string type,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    )
    {
        var isTrade = type == ActivityTypes.Trade;
        var adds = t.adds ?? [];
        var drops = t.drops ?? [];
        var moves = isTrade
            ? TradeMoves(adds, drops, teamNames, snapshot)
            : PlainMoves(adds, drops, teamNames, snapshot);
        var picks = isTrade ? Picks(t.draft_picks) : null;
        if (moves.Count == 0 && !IsPickOnlyTrade(adds, drops, picks))
            return null;

        return new ActivityEntryDto(
            t.transaction_id ?? $"{t.type}-{at}",
            DateTimeOffset.FromUnixTimeMilliseconds(at),
            type,
            SleeperTransactionRules.IsComplete(t.status)
                ? ActivityStatuses.Complete
                : ActivityStatuses.Pending,
            moves,
            type == ActivityTypes.WaiverClaim ? SleeperTransactionRules.BidOf(t) : null,
            picks
        );
    }

    // Picks stand alone only when the raw transaction moved no players at all.
    private static bool IsPickOnlyTrade(
        Dictionary<string, int> adds,
        Dictionary<string, int> drops,
        List<ActivityPickDto>? picks
    ) => picks is not null && adds.Count == 0 && drops.Count == 0;

    private static string? TypeOf(string type, bool hasAdds) =>
        type.ToLowerInvariant() switch
        {
            "waiver" => ActivityTypes.WaiverClaim,
            "free_agent" => hasAdds ? ActivityTypes.FreeAgentAdd : ActivityTypes.Drop,
            "trade" => ActivityTypes.Trade,
            "commissioner" => ActivityTypes.Commissioner,
            _ => null,
        };

    private static List<ActivityMoveDto> PlainMoves(
        Dictionary<string, int> adds,
        Dictionary<string, int> drops,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    ) =>
        adds.Select(kv => Move(ActivityMoveKinds.Add, kv.Key, kv.Value, null, teamNames, snapshot))
            .Concat(
                drops.Select(kv =>
                    Move(ActivityMoveKinds.Drop, kv.Key, kv.Value, null, teamNames, snapshot)
                )
            )
            .OfType<ActivityMoveDto>()
            .ToList();

    // A trade lists each side's incoming players; the matching drop names the giving team.
    private static List<ActivityMoveDto> TradeMoves(
        Dictionary<string, int> adds,
        Dictionary<string, int> drops,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    ) =>
        adds.Select(kv =>
                Move(
                    ActivityMoveKinds.Add,
                    kv.Key,
                    kv.Value,
                    drops.TryGetValue(kv.Key, out var from) ? from : null,
                    teamNames,
                    snapshot
                )
            )
            .OfType<ActivityMoveDto>()
            .ToList();

    private static ActivityMoveDto? Move(
        string kind,
        string playerId,
        int rosterId,
        int? fromRosterId,
        IReadOnlyDictionary<int, string> teamNames,
        PlayersSnapshot snapshot
    )
    {
        if (!SleeperTransactionRules.TryGetPlayer(playerId, snapshot, out var player))
            return null;

        var teamName = teamNames.TryGetValue(rosterId, out var name)
            ? name
            : TeamIds.FallbackName(rosterId);
        var fromTeamId = fromRosterId is int from ? TeamIds.ForRoster(from) : null;
        return new ActivityMoveDto(kind, player, TeamIds.ForRoster(rosterId), teamName, fromTeamId);
    }

    private static List<ActivityPickDto>? Picks(List<SleeperDraftPick>? picks)
    {
        var mapped = new List<ActivityPickDto>();
        foreach (var p in picks ?? [])
        {
            if (
                p.previous_owner_id is int from
                && p.owner_id is int to
                && int.TryParse(
                    p.season,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var season
                )
            )
                mapped.Add(
                    new ActivityPickDto(
                        season,
                        p.round,
                        TeamIds.ForRoster(from),
                        TeamIds.ForRoster(to)
                    )
                );
        }

        return mapped.Count == 0 ? null : mapped;
    }
}
